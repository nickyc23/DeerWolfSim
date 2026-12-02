using UnityEditor;
using UnityEngine;

namespace DeerWolfSim.Editor
{
    [CustomEditor(typeof(PlaneHabitatGenerator))]
    public sealed class PlaneHabitatGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var generator = (PlaneHabitatGenerator)target;
            EditorGUILayout.HelpBox("Trees, grass, and ponds use the whole plane. Leave Use Fixed Seed off for a new layout on every Play or regeneration. Pond Ground Offset keeps water above the ground.", MessageType.Info);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.IntField("Last Generated Seed", generator.LastGeneratedSeed);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
                if (GUILayout.Button("Regenerate Habitat (Play Mode)")) generator.Generate();
        }
    }
}
