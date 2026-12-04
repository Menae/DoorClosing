using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

internal abstract class GameplaySettingsEditor : Editor
{
    protected VisualElement InspectorWithLabels(params (string field, string caption)[] labels)
    {
        var root = new VisualElement();
        InspectorElement.FillDefaultInspector(root, serializedObject, this);
        foreach (var (field, caption) in labels)
            root.Query<PropertyField>().Where(p => p.bindingPath == field).First().label = caption;
        return root;
    }
}

[CanEditMultipleObjects, CustomEditor(typeof(BeatDefinition))]
internal sealed class BeatDefinitionEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() =>
        InspectorWithLabels(("fatalGraceTimeout", "猶予の時間切れで死亡"));
}

[CanEditMultipleObjects, CustomEditor(typeof(OverloadPresentation))]
internal sealed class OverloadPresentationEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() =>
        InspectorWithLabels(("buzzerGain", "満員ブザーの音量倍率"));
}

[CanEditMultipleObjects, CustomEditor(typeof(PillarBlockade))]
internal sealed class PillarBlockadeEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() => InspectorWithLabels(
        ("column", "柱の形"),
        ("firstDelay", "越えてから最初の柱まで（秒）"),
        ("fillSeconds", "最初から封鎖まで（秒）"),
        ("count", "増える柱の本数"),
        ("crushDelay", "封鎖から暗転まで（秒）"),
        ("volume", "柱の衝撃音量"));
}

[CanEditMultipleObjects, CustomEditor(typeof(DoorwayReturn))]
internal sealed class DoorwayReturnEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() => InspectorWithLabels(
        ("threshold", "8階の敷居"),
        ("hallDoor", "1階の非常扉"),
        ("hinge", "非常扉の丁番"),
        ("elevator", "かごの方向"),
        ("player", "主人公"),
        ("slam", "非常扉の閉まる音"),
        ("speed", "自動歩行の速さ（m/秒）"),
        ("slamVolume", "非常扉の閉まる音量"));
}

[CanEditMultipleObjects, CustomEditor(typeof(OtherHomePresentation))]
internal sealed class OtherHomePresentationEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() => InspectorWithLabels(
        ("fatalViewSeconds", "朽ちた玄関を見せる秒数"),
        ("decay", "朽ちた玄関"),
        ("hallView", "濡れた805から見えるホール"),
        ("genkan", "通常の玄関内部"),
        ("hallViewSeconds", "805が開いてから歩き出すまで（秒）"));
}

[CanEditMultipleObjects, CustomEditor(typeof(ElevatorController))]
internal sealed class ElevatorControllerEditor : GameplaySettingsEditor
{
    public override VisualElement CreateInspectorGUI() => InspectorWithLabels(
        ("runawayClunkVolume", "暴走の停止音量"));
}
