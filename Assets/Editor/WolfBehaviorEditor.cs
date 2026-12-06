using UnityEditor;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    [CustomEditor(typeof(WolfBehavior))]
    public sealed class WolfBehaviorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var wolf = (WolfBehavior)target;
            var stats = wolf.GetComponent<animalStats>();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Death Controls", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(!Application.isPlaying || stats == null || stats.isDead))
            {
                if (GUILayout.Button("Die")) stats.Die();
            }
        }
    }
}
