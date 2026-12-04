using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EntranceAccessController))]
public sealed class EntranceAuthoringEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("805の郵便受けを開けると操作盤で自動扉を開けられます。", MessageType.Info);
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("doorSeconds"), new GUIContent("自動扉の開く時間（秒）"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("doorTravel"), new GUIContent("片側の移動量（m）"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("keyVolume"), new GUIContent("キー操作音量"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("doorVolume"), new GUIContent("自動扉の動作音量"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("exhibitionDoorVolume"), new GUIContent("展示時の自動扉の音量"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("rejectedSound"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("rejectedVolume"), new GUIContent("拒否音量"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("keySound"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("doorSound"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("mailboxSound"));
        serializedObject.ApplyModifiedProperties();
        if (GUILayout.Button("操作盤の配置・大きさを選択"))
        {
            var display = serializedObject.FindProperty("display").objectReferenceValue as Component;
            if (display != null) Selection.activeGameObject = display.transform.parent.gameObject;
        }
    }
}

[CustomEditor(typeof(HomecomingPresentation))]
public sealed class HomecomingPresentationEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("説明本文を出さず入口から開始し、通常帰宅後は短い暗転で翌夜へ進みます。文章はテキスト編集の各カテゴリで編集してください。", MessageType.Info);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("fadeInSeconds"), new GUIContent("暗転から戻る時間（秒）"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("nightBlackSeconds"), new GUIContent("翌夜までの暗転（秒）"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("followingNightStart"), new GUIContent("翌夜・死亡再開の位置"));
        serializedObject.ApplyModifiedProperties();
    }
}
