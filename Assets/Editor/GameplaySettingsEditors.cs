using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

internal abstract class GameplaySettingsEditor : Editor
{
    protected VisualElement InspectorWithLabel(string field, string caption)
    {
        var root = new VisualElement();
        InspectorElement.FillDefaultInspector(root, serializedObject, this);
        root.Query<PropertyField>().Where(p => p.bindingPath == field).First().label = caption;
        return root;
    }
}

[CanEditMultipleObjects, CustomEditor(typeof(BeatDefinition))]
internal sealed class BeatDefinitionEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() =>
        InspectorWithLabel("fatalGraceTimeout", "猶予の時間切れで死亡");
}

[CanEditMultipleObjects, CustomEditor(typeof(OverloadPresentation))]
internal sealed class OverloadPresentationEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() =>
        InspectorWithLabel("buzzerGain", "満員ブザーの音量倍率");
}
