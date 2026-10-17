using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 펍 손님 NPC 관리자 생성. 북쪽 문(바깥·실내)과 바의 의자를 이어 준다.
public static partial class TestSceneSetupTool
{
    private const float PubAisleLocalX = -2.4f; // 실내에서 의자로 가는 세로 통로 (바 카운터 세로 부분의 왼쪽)

    /// <summary>
    /// 손님 관리자(PubCustomerManager)를 만든다. 손님은 주차한 차에서 내려 북쪽 문으로 들어가 의자에 앉았다가 돌아간다.
    /// BuildPubBar(의자)와 BuildPubNorthDoors(문 앞 자리) 뒤에 부른다.
    /// </summary>
    private static void BuildPubCustomers(Transform pubExterior, Transform pubInterior)
    {
        Transform lotDoor = pubExterior.Find("Spawn_Lot");
        Transform insideDoor = pubInterior.Find("Spawn_PubInterior_North");
        Transform stools = pubInterior.Find("Bar/Stools");
        if (lotDoor == null || insideDoor == null || stools == null)
        {
            Debug.LogWarning("[TestSceneSetupTool] 북쪽 문이나 바 의자를 찾지 못해 펍 손님을 만들지 않습니다.");
            return;
        }

        // 의자마다 다가가는 쪽: 세로 카운터 왼쪽 의자는 왼쪽에서, 가로 카운터 아래 의자는 아래에서
        List<Transform> seats = new List<Transform>();
        List<Vector2> approach = new List<Vector2>();
        foreach (Transform stool in stools)
        {
            seats.Add(stool);
            approach.Add(stool.name.StartsWith("Stool_Left") ? new Vector2(-1.2f, 0f) : new Vector2(0f, -1.2f));
        }

        // 의자가 다 찼을 때 서서 마실 자리: 홀 왼쪽 빈 바닥에 몇 군데
        Transform spots = new GameObject("Customer_StandingSpots").transform;
        spots.SetParent(pubInterior, false);
        List<Transform> standing = new List<Transform>();
        Vector2[] spotLocals = { new Vector2(-6f, 4f), new Vector2(-8f, 1f), new Vector2(-5f, -3f), new Vector2(-9f, -5f), new Vector2(-4f, -7f), new Vector2(-10f, 6f) };
        for (int i = 0; i < spotLocals.Length; i++)
        {
            Transform spot = new GameObject("Spot_" + (i + 1)).transform;
            spot.SetParent(spots, false);
            spot.localPosition = spotLocals[i];
            standing.Add(spot);
        }

        GameObject obj = new GameObject("PubCustomerManager");
        PubCustomerManager manager = obj.AddComponent<PubCustomerManager>();
        SerializedObject so = new SerializedObject(manager);
        so.FindProperty("lotDoorPoint").objectReferenceValue = lotDoor;
        so.FindProperty("insideDoorPoint").objectReferenceValue = insideDoor;
        so.FindProperty("frontInsideDoorPoint").objectReferenceValue = pubInterior.Find("Spawn_PubInterior"); // 걸어서 온 손님은 정문으로
        SetObjectArray(so.FindProperty("seats"), seats);
        SetObjectArray(so.FindProperty("standingSpots"), standing);
        SerializedProperty approachProp = so.FindProperty("seatApproach");
        approachProp.arraySize = approach.Count;
        for (int i = 0; i < approach.Count; i++) approachProp.GetArrayElementAtIndex(i).vector2Value = approach[i];
        so.FindProperty("insideAisleX").floatValue = pubInterior.position.x + PubAisleLocalX;
        so.FindProperty("bodySprite").objectReferenceValue = GetOrCreateSquareSprite();
        so.ApplyModifiedProperties();
    }

    private static void SetObjectArray(SerializedProperty property, List<Transform> values)
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
