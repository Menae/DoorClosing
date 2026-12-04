using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Fields = ElevatorTuning.SerializedFields;

[CustomEditor(typeof(ElevatorTuning))]
public sealed class ElevatorTuningEditor : Editor
{
    private readonly List<string> drawnFields = new();

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        drawnFields.Clear();
        drawnFields.Add("m_Script");
        EditorGUILayout.HelpBox("Play中の変更は止めると戻る。決めた値はPlayを止めてから入れて保存。", MessageType.Info);
        EditorGUILayout.LabelField("走行", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            Draw(Fields.Speed, "速さ（m/分）");
            serializedObject.ApplyModifiedProperties();
            float seconds = ((ElevatorTuning)target).TravelSeconds(7);
            GUILayout.Label($"1階→8階 約{seconds:0.#}秒", GUILayout.ExpandWidth(false));
        }
        Draw(Fields.Ramp, "加速・減速（各秒）");
        Draw(Fields.DoorSlide, "開閉（秒）");
        Draw(Fields.DoorHold, "開いたまま待つ（秒）");
        Draw(Fields.ArrivalDoorDelay, "チャイムから開扉まで（秒）");
        Draw(Fields.RunawayFloorInterval, "暴走の階数上昇間隔（秒）");
        Draw(Fields.SameFloorReturn, "同じ階へ戻る走行（秒）");
        Draw(Fields.RepresentedTravel, "同じ怪異を見せ直す走行（秒）");
        Draw(Fields.EmergencyStop, "止まっている時間（秒）");
        Draw(nameof(ElevatorTuning.ボタンの受け付け音), "ボタンの受け付け音（0〜1）");
        Draw(Fields.DriveVolume, "走行音（0〜1）");
        Draw(Fields.DoorVolume, "扉の動作音（0〜1）");
        Draw(Fields.ChimeVolume, "到着チャイム（0〜1）");
        Draw(Fields.AnomalyDriveVolume, "怪異の走行音（0〜1）");
        Draw(Fields.FootstepVolume, "足音（0〜1）");
        Draw(Fields.VentVolume, "換気音（0〜1）");
        DrawPropertiesExcluding(serializedObject, drawnFields.ToArray());
        serializedObject.ApplyModifiedProperties();
    }

    private void Draw(string field, string label)
    {
        var property = serializedObject.FindProperty(field);
        if (property == null)
        {
            EditorGUILayout.HelpBox($"{label} の項目が見つかりません（{field}）。", MessageType.Warning);
            return;
        }
        drawnFields.Add(field);
        EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip));
    }
}
