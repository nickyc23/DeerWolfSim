using UnityEditor;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    [CustomEditor(typeof(HabitatResource))]
    public sealed class HabitatResourceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.HelpBox("Depletion is manual until animal feeding/drinking is connected. Recovery uses the scene's simulation clock. Each depletion increases the next delay; a full available day without consumption reduces it by one.", MessageType.Info);
            if (!Application.isPlaying) return;
            var resource = (HabitatResource)target;
            EditorGUILayout.LabelField("Available", $"{resource.Amount:0.##} / {resource.Capacity:0.##}");
            if (resource.CanRegrow) EditorGUILayout.LabelField("Next depletion recovery", $"{resource.NextRecoveryDays} game day(s)");
            if (resource.IsDepleted && resource.CanRegrow)
                EditorGUILayout.LabelField("Regrowth remaining", $"{resource.DaysUntilRegrowth:0.000} game day(s)");
            if (!resource.CanRegrow)
                EditorGUILayout.HelpBox("This resource is permanently depleted when empty; it will never regrow.", MessageType.Info);
            if (!resource.HasClock)
                EditorGUILayout.HelpBox("No simulation clock is bound. Add a configured DayNightCycle before Play.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(!resource.HasClock || resource.IsDepleted))
            {
                if (GUILayout.Button("Consume 25%")) resource.Consume(resource.Capacity * .25f);
                if (GUILayout.Button("Deplete resource")) resource.Deplete();
            }
            Repaint();
        }
    }
}
