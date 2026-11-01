using UnityEditor;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    [CustomEditor(typeof(ForestGenerator))]
    public sealed class ForestGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.HelpBox("Painted layout preserves your scene. Disable it to generate a random forest on Play. Density is trees per 100 square meters of the border; spacing limits crowding. Stop Play to restore the original forest.", MessageType.Info);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
                if (GUILayout.Button("Regenerate Forest (Play Mode)"))
                    ((ForestGenerator)target).Rebuild();
        }
    }
}
