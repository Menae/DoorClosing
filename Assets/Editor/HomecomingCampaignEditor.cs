using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(HomecomingCampaign))]
public sealed class HomecomingCampaignEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("零夜と1〜4夜。乗車中の怪異と、本物の8階が来る回を挑戦ごとに抽選します。OFFならRun Managerの比較リストを使用します。", MessageType.Info);
        using (new EditorGUI.DisabledScope(Application.isPlaying))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("playFullStory"), new GUIContent("本編の全5夜を遊ぶ"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("firstNight"), new GUIContent("怪異の候補 A"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("secondNight"), new GUIContent("怪異の候補 B"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("otherHomes"), new GUIContent("別階の自宅の候補"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("showcases"), new GUIContent("偽8階の見せ場"), true);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("showcaseChance"), new GUIContent("空き枠がある挑戦での出現率"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("nights"), new GUIContent("零夜〜4夜の構成"), true);
        if (Application.isPlaying)
        {
            var campaign = (HomecomingCampaign)target;
            EditorGUILayout.LabelField("現在の夜 / 試行", campaign.CurrentNight + " / " + campaign.Attempt);
            EditorGUILayout.LabelField("現在の乗車 / 本物の8階", campaign.CurrentRide + " / " + campaign.HomeRide);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
