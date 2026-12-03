using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlayerLook)), CanEditMultipleObjects]
public sealed class PlayerLookEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var property = serializedObject.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;
            string label = property.name switch
            {
                "moveSpeed" => "歩き（m/秒）",
                "sprintSpeed" => "走り（m/秒）",
                "enableSprint" => "Shift で走る",
                _ => property.displayName
            };
            using (new EditorGUI.DisabledScope(property.name == "m_Script"))
                EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip), true);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
