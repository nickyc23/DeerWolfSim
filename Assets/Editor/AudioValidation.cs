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
    // Run in a separate batch process. Uses the real scene and placement path, without saving it.
    public static class AudioValidation
    {
        private const string Pending = "DeerWolfSim.AudioValidation";
        private static IEnumerator<double> checks;
        private static double next, deadline;
        private static string runtimeError;

        public static void Run() => Begin("SampleScene");
        public static void RunMain() => Begin("Main Scene");

        private static void Begin(string scene)
        {
            DayNightValidation.CheckClock();
            EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity");
            Require(Object.FindAnyObjectByType<SimulationAudio>() != null, scene + " has no audio component.");
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            Application.targetFrameRate = 60;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            runtimeError = null;
            checks = Checks();
            next = EditorApplication.timeSinceStartup + 3;
            deadline = next + 60;
            Application.logMessageReceived += Capture;
            EditorApplication.update += Tick;
        }

        private static void Capture(string message, string trace, LogType type)
        {
            if (type == LogType.Exception && trace.Contains("UnityEditor.Search.SearchDatabase"))
            {
                Debug.LogWarning("Validation: ignored Unity editor search-index exception (not a game script).");
                return;
            }
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) runtimeError = message;
        }

        private static void Tick()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Audio validation timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < next) return;
                Require(runtimeError == null, runtimeError);
                if (checks.MoveNext()) next = EditorApplication.timeSinceStartup + checks.Current;
                else
                {
                    Debug.Log("Audio and day/night validation passed: supplied clips, fade-in, success-only placement pop, repeat placement, pause/speed, night crossfade, lighting, loop wrap, mute, disable/re-enable lifecycle.");
                    Finish(0);
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }

        internal static IEnumerator<double> Checks()
        {
            var audio = Object.FindAnyObjectByType<SimulationAudio>();
            var sources = audio.GetComponents<AudioSource>();
            Require(sources.Length == 3, "Expected day, night and placement sources.");
            var ambience = sources.Single(s => s.loop && s.clip.name == "DayAmbience");
            var night = sources.Single(s => s.loop && s.clip.name == "NightAmbience");
            var pop = sources.Single(s => !s.loop);
            Require(ambience.clip.length > 1 && night.clip.length > 1, "Ambience clips missing or too short.");
            Require(pop.clip != null && pop.clip.name == "PlacementPop" && pop.clip.length > .05f, "Placement clip missing or incorrect.");
            CheckSamples(ambience.clip);
            CheckSamples(night.clip);
            CheckSamples(pop.clip);
            Require(ambience.isPlaying && ambience.volume > 0, "Background did not start/fade in.");
            Require(ambience.spatialBlend == 0 && pop.spatialBlend == 0, "Audio should be independent of camera distance.");
            Require(Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Count(l => l.enabled) == 1,
                "Expected exactly one active audio listener.");
            Require(!pop.isPlaying, "Placement sound played before a placement.");

            var placer = Object.FindAnyObjectByType<PlacePrefab>(FindObjectsInactive.Include);
            var habitat = Object.FindAnyObjectByType<PlaneHabitatGenerator>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Deer_001.prefab");
            GameObject placed = null;
            RaycastHit placedHit = default;
            for (int attempt = 0; attempt < 400 && placed == null; attempt++)
            {
                var point = habitat.transform.position + new Vector3(-80 + attempt % 20 * 8, 50, -80 + attempt / 20 * 8);
                if (!Physics.Raycast(point, Vector3.down, out var hit, 100, LayerMask.GetMask("Ground"))) continue;
                placed = placer.TryPlace(prefab, 1, 0, hit);
                if (placed != null) placedHit = hit;
            }
            Require(placed != null && pop.isPlaying, "Successful placement did not play its pop.");
            placed.GetComponent<DeerBehavior>().canWander = false;
            // The editor clock can advance while the audio thread is starting its buffered playback.
            // Validate the clip length above, then allow a bounded mixer drain instead of a fixed .3s delay.
            double popDeadline = EditorApplication.timeSinceStartup + pop.clip.length + 2;
            double popDspStart = AudioSettings.dspTime;
            while (pop.isPlaying && EditorApplication.timeSinceStartup < popDeadline) yield return .05;
            Require(!pop.isPlaying && !pop.loop,
                $"Placement sound did not finish (DSP advanced {AudioSettings.dspTime - popDspStart:F3}s).");
            Physics.SyncTransforms();
            Require(placer.TryPlace(prefab, 1, 0, placedHit) == null, "Expected occupied placement to be rejected.");
            Require(!pop.isPlaying, "Rejected placement played a pop.");
            SimulationAudio.PlayPlacement();
            Require(pop.isPlaying, "A later placement sound could not replay.");
            yield return .3;

            // Audio runs on real time, regardless of simulation speed or a game-speed pause.
            var controller = Object.FindAnyObjectByType<gameController>();
            controller.gameSpeed = 0;
            yield return .1;
            var cycle = Object.FindAnyObjectByType<DayNightCycle>();
            Require(cycle != null && cycle.Settings != null, "Day/night cycle or settings missing.");
            double pausedDay = cycle.TotalDays;
            float before = ambience.time;
            yield return .3;
            Require(ambience.isPlaying && ambience.time != before && ambience.pitch == 1 && pop.pitch == 1,
                "Simulation pause/speed changed the audio playback.");
            Require(Math.Abs(cycle.TotalDays - pausedDay) < .000001, "Calendar advanced while paused.");
            float daytimeIntensity = RenderSettings.sun.intensity;
            cycle.Clock.Advance((22 - cycle.Hour + 24) % 24, 24);
            yield return .1;
            Require(!cycle.IsDay && night.volume > .14f && ambience.volume < .001f, "Night ambience did not replace daytime audio.");
            Require(RenderSettings.sun.intensity < daytimeIntensity, "Night did not dim lighting.");
            Require(night.isPlaying && night.pitch == 1, "Night ambience is not playing at natural pitch.");
            SavePreview("night");
            night.time = night.clip.length - .1f;
            yield return .4;
            Require(night.isPlaying && night.time < 2, "Night loop did not wrap.");
            cycle.Clock.Advance(8, 24); // 22:00 -> next day at 06:00.
            cycle.Clock.Advance(.5, 24);
            yield return .1;
            Require(night.volume > .05f && ambience.volume > .05f, "Dawn did not blend the two clips.");
            cycle.Clock.Advance(5.5, 24);
            yield return .1;
            Require(cycle.IsDay && ambience.volume > .14f && night.volume < .001f, "Daytime ambience did not return.");
            SavePreview("day");
            controller.gameSpeed = 4;
            yield return .1;
            double speedStart = cycle.TotalDays;
            float scaledStart = Time.time;
            yield return .5;
            Require(cycle.TotalDays > speedStart && Math.Abs((cycle.TotalDays - speedStart) * cycle.Settings.secondsPerDay - (Time.time - scaledStart)) < .1,
                "Calendar is not following scaled simulation time.");
            Require(ambience.pitch == 1 && night.pitch == 1, "Game speed changed ambience pitch.");
            controller.gameSpeed = 1;
            ambience.time = ambience.clip.length - .1f;
            yield return .4;
            Require(ambience.isPlaying && ambience.time < 2, "Forest loop did not wrap.");

            var settings = new SerializedObject(audio);
            settings.FindProperty("ambienceVolume").floatValue = 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
            yield return .1;
            Require(Mathf.Approximately(ambience.volume, 0), "Ambience volume control does not mute.");
            settings.Update();
            settings.FindProperty("ambienceVolume").floatValue = .15f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            audio.enabled = false;
            Require(!ambience.isPlaying && !night.isPlaying && !pop.isPlaying, "Disabling component did not stop audio.");
            SimulationAudio.PlayPlacement();
            Require(!pop.isPlaying, "Disabled audio still played placement sound.");
            audio.enabled = true;
            Require(ambience.isPlaying && Mathf.Approximately(ambience.volume, 0), "Re-enable did not restart fade-in.");
            yield return 2.2;
            Require(ambience.isPlaying && Mathf.Abs(ambience.volume - .15f) < .01f, "Fade did not reach configured volume.");

            var liveSky = RenderSettings.skybox;
            double disabledAt = cycle.TotalDays;
            cycle.enabled = false;
            Require(RenderSettings.skybox != liveSky, "Disabling cycle did not restore the original skybox.");
            yield return .1;
            Require(cycle.TotalDays == disabledAt, "Disabled cycle advanced.");
            cycle.enabled = true;
            Require(cycle.TotalDays == disabledAt && RenderSettings.sun != null, "Re-enable reset the calendar or lost the sun.");
        }

        private static void SavePreview(string phase)
        {
            Directory.CreateDirectory("Logs/DayNight");
            var camera = Camera.main;
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var target = new RenderTexture(1280, 720, 24);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                pixels.Apply();
                File.WriteAllBytes($"Logs/DayNight/{camera.gameObject.scene.name}-{phase}.png", pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                Object.Destroy(pixels);
                target.Release();
                Object.Destroy(target);
            }
        }

        private static void CheckSamples(AudioClip clip)
        {
            if (clip.loadType == AudioClipLoadType.Streaming)
            {
                Require(clip.loadState == AudioDataLoadState.Loaded, "Streaming audio did not load: " + clip.name);
                Debug.Log($"Audio clip {clip.name}: {clip.length:F2}s, {clip.channels} channels, streaming.");
                return;
            }
            var samples = new float[clip.samples * clip.channels];
            Require(clip.GetData(samples, 0), "Could not read audio samples: " + clip.name);
            float peak = samples.Max(v => Mathf.Abs(v));
            Require(peak > .01f && peak <= 1, "Clip is silent or clipped: " + clip.name);
            Debug.Log($"Audio clip {clip.name}: {clip.length:F2}s, {clip.channels} channels, peak {peak:F3}.");
        }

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
