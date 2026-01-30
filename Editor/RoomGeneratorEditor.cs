using UnityEngine;
using UnityEditor;

namespace ProceduralFurniture.Editor
{
    [CustomEditor(typeof(RoomGenerator))]
    public class RoomGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            RoomGenerator generator = (RoomGenerator)target;

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Quick Actions", EditorStyles.boldLabel);

            if (GUILayout.Button("Generate Room", GUILayout.Height(30)))
            {
                generator.GenerateRoom();
            }

            if (GUILayout.Button("Clear Furniture", GUILayout.Height(30)))
            {
                generator.ClearPreviousFurniture();
            }

            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox(
                "Setup Instructions:\n" +
                "1. Tag your floor objects with 'Ground' tag\n" +
                "2. Set Ground Layer on floor colliders\n" +
                "3. Set Obstruction Layer on walls/obstacles\n" +
                "4. Create FurnitureData assets via Create > Procedural Furniture\n" +
                "5. Add FurnitureData assets to the Furniture List",
                MessageType.Info
            );
        }
    }
}
