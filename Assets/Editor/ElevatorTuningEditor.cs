using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ElevatorTuning))]
public sealed class ElevatorTuningEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("Play中の変更は止めると戻る。決めた値はPlayを止めてから入れて保存。", MessageType.Info);
        EditorGUILayout.LabelField("走行", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            Draw("speedMetresPerMinute", "速さ（m/分）");
            serializedObject.ApplyModifiedProperties();
            float seconds = ((ElevatorTuning)target).TravelSeconds(7);
            GUILayout.Label($"1階→8階 約{seconds:0.#}秒", GUILayout.ExpandWidth(false));
        }
        Draw("rampSeconds", "加速・減速（各秒）");
        Draw("doorSlideSeconds", "開閉（秒）");
        Draw("doorHoldSeconds", "開いたまま待つ（秒）");
        Draw("チャイムから開扉まで", "チャイムから開扉まで（秒）");
        Draw("怪異の階数上昇間隔", "暴走の階数上昇間隔（秒）");
        Draw("sameFloorReturnSeconds", "同じ階へ戻る走行（秒）");
        Draw("representedTravelSeconds", "同じ怪異を見せ直す走行（秒）");
        Draw("emergencyStopSeconds", "止まっている時間（秒）");
        Draw("走行音", "走行音（0〜1）");
        Draw("扉の動作音", "扉の動作音（0〜1）");
        Draw("到着チャイム", "到着チャイム（0〜1）");
        Draw("怪異の走行音", "怪異の走行音（0〜1）");
        Draw("足音", "足音（0〜1）");
        Draw("換気音", "換気音（0〜1）");
        serializedObject.ApplyModifiedProperties();
    }

    private void Draw(string field, string label)
    {
        var property = serializedObject.FindProperty(field);
        EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip));
    }
}
