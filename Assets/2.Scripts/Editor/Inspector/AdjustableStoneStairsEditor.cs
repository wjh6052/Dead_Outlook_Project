using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AdjustableStoneStairs))]
public sealed class AdjustableStoneStairsEditor : Editor
{
    private static readonly string[] Directions = { "직진 (Straight)", "왼쪽 90° (Left)", "오른쪽 90° (Right)", "오른쪽 180° (Switchback)", "왼쪽 180° (Left Switchback)" }; // 새 구간의 방향

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var stairs = (AdjustableStoneStairs)target;
        var flights = new List<AdjustableStoneStairs.Flight>(stairs.GetFlights());
        EditorGUILayout.LabelField("계단 구간 (Flights)", EditorStyles.boldLabel);
        EditorGUILayout.LabelField(
            new GUIContent("현재 총길이 (Total Length)", "계단을 펼쳤을 때 출발부, 각 구간과 중간참, 도착부를 합한 수평 길이입니다."),
            new GUIContent($"{stairs.CurrentTotalLength:F2} m"));
        EditorGUILayout.LabelField(
            new GUIContent("현재 총높이 (Total Height)", "각 구간의 단높이를 합한 출발 보행면과 도착 보행면 사이의 높이입니다."),
            new GUIContent($"{stairs.CurrentTotalHeight:F2} m"));
        EditorGUI.BeginChangeCheck();
        for (int i = 0; i < flights.Count; i++)
        {
            var flight = flights[i];
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField($"계단 {i + 1}", EditorStyles.boldLabel);
                if (i > 0)
                    flight.Direction = (AdjustableStoneStairs.EFlightDirection)EditorGUILayout.Popup("중간참 방향 (Direction)", (int)flight.Direction, Directions);
                float length = EditorGUILayout.DelayedFloatField(
                    new GUIContent("참 길이 (Landing Length)", "이 구간의 첫 단 앞에 놓이는 참의 실제 길이(m)입니다. 0이면 참 없이 이어집니다."),
                    flight.LandingLength);
                flight.LandingLength = float.IsFinite(length) ? Mathf.Max(0f, length) : flight.LandingLength;
                int steps = EditorGUILayout.DelayedIntField("단수 (Steps)", flight.Steps);
                if (steps != flight.Steps) flight.Steps = Mathf.Max(0, steps);
                flight.LeftRailing = EditorGUILayout.Toggle("왼쪽 난간 (Left Railing)", flight.LeftRailing);
                flight.RightRailing = EditorGUILayout.Toggle("오른쪽 난간 (Right Railing)", flight.RightRailing);
                flights[i] = flight;
            }
        }
        bool changed = EditorGUI.EndChangeCheck();
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(new GUIContent("+", "중간참과 계단 구간을 끝에 추가합니다."), GUILayout.Width(28f)))
            {
                flights.Add(new AdjustableStoneStairs.Flight
                {
                    Steps = flights[flights.Count - 1].Steps,
                    LandingLength = AdjustableStoneStairs.DefaultLandingLength,
                    LeftRailing = flights[flights.Count - 1].LeftRailing,
                    RightRailing = flights[flights.Count - 1].RightRailing
                });
                changed = true;
            }
            using (new EditorGUI.DisabledScope(flights.Count <= 1))
            {
                if (GUILayout.Button(new GUIContent("−", "마지막 계단 구간과 그 앞의 중간참을 제거합니다."), GUILayout.Width(28f)))
                {
                    flights.RemoveAt(flights.Count - 1);
                    changed = true;
                }
            }
        }
        if (changed)
        {
            var list = serializedObject.FindProperty("Flights");
            list.arraySize = flights.Count;
            for (int i = 0; i < flights.Count; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("Steps").intValue = flights[i].Steps;
                entry.FindPropertyRelative("Direction").enumValueIndex = (int)flights[i].Direction;
                entry.FindPropertyRelative("LandingLength").floatValue = flights[i].LandingLength;
                entry.FindPropertyRelative("LeftRailing").boolValue = flights[i].LeftRailing;
                entry.FindPropertyRelative("RightRailing").boolValue = flights[i].RightRailing;
            }
            serializedObject.FindProperty("HasFlightSettings").boolValue = true;
            serializedObject.FindProperty("HasFlightLandingLengths").boolValue = true;
            if (stairs.UsesLegacyFlights)
                serializedObject.FindProperty("EditedFlights").boolValue = true;
        }
        DrawPropertiesExcluding(serializedObject, "m_Script");
        serializedObject.ApplyModifiedProperties();
    }
}
