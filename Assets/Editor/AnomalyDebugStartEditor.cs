using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AnomalyDebugStart))]
public sealed class AnomalyDebugStartEditor : Editor
{
    private BeatDefinition[] anomalies;
    private string[] names;
    private static readonly string[] Nights = { "零夜", "1夜", "2夜", "3夜", "4夜" };

    private void OnEnable()
    {
        anomalies = AssetDatabase.FindAssets("t:BeatDefinition", new[] { "Assets/Data" })
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Select(AssetDatabase.LoadAssetAtPath<BeatDefinition>)
            .Where(beat => beat != null && beat.Category != AnomalyCategory.Normal)
            .OrderBy(beat => beat.name, StringComparer.Ordinal)
            .ToArray();
        names = new[] { "選択してください" }.Concat(anomalies.Select(beat => beat.name)).ToArray();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var anomaly = serializedObject.FindProperty("anomaly");
        int index = Array.IndexOf(anomalies, anomaly.objectReferenceValue) + 1;
        int selected = EditorGUILayout.Popup("最初の乗車に出す怪異", index, names);
        if (selected != index)
            anomaly.objectReferenceValue = selected == 0 ? null : anomalies[selected - 1];

        var night = serializedObject.FindProperty("night");
        night.intValue = EditorGUILayout.Popup("夜（猶予など）", night.intValue, Nights);
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.HelpBox("怪異と夜を選び、Play を押してください。入口ロビーから始まります。", MessageType.Info);
    }
}
