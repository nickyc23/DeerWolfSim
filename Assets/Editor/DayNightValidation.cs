using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeerWolfSim.Editor
{
    public static class DayNightValidation
    {
        public static void CheckDaySpeed()
        {
            CheckClock();
            var settings = ScriptableObject.CreateInstance<DayNightSettings>();
            var host = new GameObject("Day speed validation");
            host.SetActive(false);
            float originalTimeScale = Time.timeScale;
            var originalSkybox = RenderSettings.skybox;
            try
            {
                // This check needs no runtime skybox material in edit mode.
                RenderSettings.skybox = null;
                settings.startingHour = 0;
                var cycle = host.AddComponent<DayNightCycle>();
                var serialized = new SerializedObject(cycle);
                serialized.FindProperty("settings").objectReferenceValue = settings;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                // Exercise the same setup and UI callbacks in a batch editor check.
                host.SetActive(true);
                host.SendMessage("Awake");
                host.SendMessage("OnEnable");
                var button = host.GetComponentInChildren<Button>();
                Require(button != null && cycle.DaySpeed == 1, "Speed button missing or initial speed incorrect.");
                var days = new List<long>();
                cycle.DayChanged += days.Add;
                for (int speed = 1; speed <= 3; speed++)
                {
                    double before = cycle.TotalDays;
                    cycle.AdvanceCalendar(60);
                    Require(Near(cycle.TotalDays - before, speed / 6.0), "Calendar did not advance at selected speed.");
                    double paused = cycle.TotalDays;
                    cycle.AdvanceCalendar(0);
                    Require(Near(paused, cycle.TotalDays), "Paused calendar advanced.");
                    ExecuteEvents.Execute(button.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
                    Require(cycle.DaySpeed == speed % 3 + 1 && Near(paused, cycle.TotalDays), "Speed click reset time or failed to cycle.");
                    Require(button.GetComponentInChildren<Text>().text.Contains(cycle.DaySpeed + "x"), "Speed label is stale.");
                }
                Require(days.Count == 1 && days[0] == 2, "Speed changes lost or duplicated midnight event.");
                Require(Time.timeScale == originalTimeScale && settings.secondsPerDay == 360, "Day speed changed global speed or shared settings.");
                Require(button.GetComponent<Image>().raycastTarget && host.GetComponentInChildren<GraphicRaycaster>() != null,
                    "Speed button cannot block clicks into the world.");
                Debug.Log("Day speed checks passed: button cycles 1x/2x/3x/1x, matching elapsed time, midnight events, pause, label, UI raycaster, unchanged global speed/settings.");
            }
            finally
            {
                host.SendMessage("OnDisable", SendMessageOptions.DontRequireReceiver);
                foreach (var canvas in host.GetComponentsInChildren<Canvas>(true))
                    UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(settings);
                RenderSettings.skybox = originalSkybox;
            }
        }

        public static void CheckClock()
        {
            var clock = new SimulationClock(3, 23);
            var days = new List<long>();
            clock.DayChanged += days.Add;
            clock.Advance(0, 600);
            Require(clock.DayNumber == 3 && Near(clock.Hour, 23) && days.Count == 0, "Pause changed calendar.");
            clock.Advance(25, 600);
            Require(clock.DayNumber == 4 && Near(clock.Hour, 0) && days.Count == 1 && days[0] == 4, "Midnight rollover failed.");
            clock.Advance(1500, 600);
            Require(clock.DayNumber == 6 && Near(clock.Hour, 12) && days.Count == 3 && days[1] == 5 && days[2] == 6,
                "Large step lost a day event.");
            double before = clock.TotalDays;
            clock.Advance(75, 300);
            Require(Near(clock.TotalDays - before, .25) && Near(clock.Hour, 18), "Day length change reset calendar.");
            Require(Near(clock.ElapsedDays, 1.0 / 24 + 2.5 + .25), "Elapsed days include starting date.");
            double regrowAt = clock.TotalDays + .5;
            clock.Advance(149, 300);
            Require(clock.TotalDays < regrowAt, "Regrowth timestamp fired early.");
            clock.Advance(2, 300);
            Require(clock.TotalDays >= regrowAt, "Regrowth timestamp was missed.");
            bool rejected = false;
            try { clock.Advance(double.NaN, 600); }
            catch (ArgumentOutOfRangeException) { rejected = true; }
            Require(rejected, "Invalid time corrupted the calendar.");

            var settings = ScriptableObject.CreateInstance<DayNightSettings>();
            try
            {
                Require(!settings.IsDay(5.99f) && settings.IsDay(6) && settings.IsDay(17.99f) && !settings.IsDay(18), "Day boundaries are incorrect.");
                Require(Near(settings.Daylight(0), 0) && Near(settings.Daylight(12), 1), "Day/night light levels are incorrect.");
                Require(Near(settings.Daylight(6.5f), .5) && Near(settings.Daylight(17.5f), .5), "Transitions are not symmetric.");
                settings.sunriseHour = 4;
                settings.sunsetHour = 22;
                Require(settings.IsDay(5) && settings.IsDay(21) && !settings.IsDay(23), "Custom sunrise/sunset ignored.");
            }
            finally { UnityEngine.Object.DestroyImmediate(settings); }
            Debug.Log("Calendar checks passed: midnight, skipped days, pause, length changes, elapsed days, regrowth timestamps, custom sunrise/sunset.");
        }

        private static bool Near(double a, double b) => Math.Abs(a - b) < 0.00001;
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
