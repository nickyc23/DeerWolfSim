using UnityEditor;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    [CustomEditor(typeof(DayNightCycle))]
    public sealed class DayNightCycleEditor : UnityEditor.Editor
    {
        private UnityEditor.Editor settingsEditor;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var cycle = (DayNightCycle)target;
            if (cycle.Settings != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("Shared settings affect both gameplay scenes. Starting day/hour apply on the next Play; other values update live.", MessageType.Info);
                CreateCachedEditor(cycle.Settings, null, ref settingsEditor);
                settingsEditor.OnInspectorGUI();
            }
            if (!Application.isPlaying || cycle.Clock == null) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Current calendar", $"Day {cycle.DayNumber}, {cycle.Hour:F2}h");
            EditorGUILayout.LabelField("Elapsed game days", cycle.ElapsedDays.ToString("F4"));
            EditorGUILayout.HelpBox("Preview buttons advance the calendar only. They do not simulate animal behavior for the skipped time.", MessageType.None);
            if (GUILayout.Button("Advance 1 game hour")) cycle.Clock.Advance(1, 24);
            if (GUILayout.Button("Advance 1 game day")) cycle.Clock.Advance(1, 1);
            Repaint();
        }

        private void OnDisable()
        {
            if (settingsEditor != null) DestroyImmediate(settingsEditor);
        }
    }
}
