using UnityEditor;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    [CustomEditor(typeof(DeerBehavior))]
    public sealed class DeerBehaviorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var deer = (DeerBehavior)target;
            var stats = deer.GetComponent<animalStats>();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Animation Controls", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!Application.isPlaying || stats == null || stats.isDead))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Start Eating")) deer.StartEating();
                    if (GUILayout.Button("Stop Eating")) deer.stopEating();
                    if (GUILayout.Button("Die")) deer.Die();
                }
            }
        }
    }
}
