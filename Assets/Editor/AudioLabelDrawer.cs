using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(AudioLabelAttribute))]
public sealed class AudioLabelDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var caption = new GUIContent(((AudioLabelAttribute)attribute).Label, property.tooltip);
        EditorGUI.PropertyField(position, property, caption, true);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) =>
        EditorGUI.GetPropertyHeight(property, label, true);
}
