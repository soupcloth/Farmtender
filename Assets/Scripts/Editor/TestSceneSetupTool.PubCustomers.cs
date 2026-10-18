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
        // 의자와 같은 순서로 놓는 자리 (Stool_X → ServeSpot_X)
        Transform spotRoot = pubInterior.Find("Bar/ServeSpots");
        SerializedProperty spotProp = so.FindProperty("serveSpots");
        spotProp.arraySize = seats.Count;
        for (int i = 0; i < seats.Count; i++)
        {
            Transform spot = spotRoot != null ? spotRoot.Find(seats[i].name.Replace("Stool_", "ServeSpot_")) : null;
            spotProp.GetArrayElementAtIndex(i).objectReferenceValue = spot != null ? spot.gameObject : null;
            BarServeSpot serve = spot != null ? spot.GetComponent<BarServeSpot>() : null;
            if (serve != null)
            {
                serve.Setup(i);
                EditorUtility.SetDirty(serve);
            }
        }
        SetObjectArray(so.FindProperty("standingSpots"), standing);
        SerializedProperty approachProp = so.FindProperty("seatApproach");
        approachProp.arraySize = approach.Count;
        for (int i = 0; i < approach.Count; i++) approachProp.GetArrayElementAtIndex(i).vector2Value = approach[i];
        so.FindProperty("insideAisleX").floatValue = pubInterior.position.x + PubAisleLocalX;
        so.FindProperty("bodySprite").objectReferenceValue = GetOrCreateSquareSprite();
        SetPersonArts(so.FindProperty("personArts"));
        so.ApplyModifiedProperties();
    }

    private static void SetObjectArray(SerializedProperty property, List<Transform> values)
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    // 사람 그림: Assets/Sprites/Characters/People/Npc_{이름}.png (완성된 색 그림)와 Npc_{이름}_shape.png (빛 받기용 실루엣).
    // Tools/PixelArt/npcs.py로 만든다. 캐릭터마다 PersonArt 하나이고, 행인·손님은 이 중 하나를 무작위로 고른다.
    // 그림이 없으면 빈 목록이 되어 행인·손님은 임시 네모로 나온다
    private const string PeopleSpriteFolder = "Assets/Sprites/Characters/People";

    private static void SetPersonArts(SerializedProperty prop)
    {
        List<Texture2D[]> kinds = new List<Texture2D[]>(); // [색 그림, 실루엣]
        if (System.IO.Directory.Exists(PeopleSpriteFolder))
        {
            string[] files = System.IO.Directory.GetFiles(PeopleSpriteFolder, "Npc_*.png");
            System.Array.Sort(files, System.StringComparer.Ordinal);
            foreach (string file in files)
            {
                string path = file.Replace('\\', '/');
                if (path.EndsWith("_shape.png")) continue;
                string shapePath = path.Substring(0, path.Length - 4) + "_shape.png";
                EnsurePixelTileImport(path); // 픽셀 그대로 (점 필터, 압축 없음, 16 PPU)
                Texture2D color = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (color == null) continue;
                Texture2D shape = null;
                if (System.IO.File.Exists(shapePath))
                {
                    EnsurePixelTileImport(shapePath);
                    shape = AssetDatabase.LoadAssetAtPath<Texture2D>(shapePath);
                }
                kinds.Add(new[] { color, shape });
            }
        }

        prop.arraySize = kinds.Count;
        string[] oldLayers = { "skin", "hair", "top", "bottom", "shoes", "face" };
        for (int i = 0; i < kinds.Count; i++)
        {
            SerializedProperty element = prop.GetArrayElementAtIndex(i);
            foreach (string layer in oldLayers) element.FindPropertyRelative(layer).objectReferenceValue = null;
            element.FindPropertyRelative("color").objectReferenceValue = kinds[i][0];
            element.FindPropertyRelative("shape").objectReferenceValue = kinds[i][1];
        }
        if (kinds.Count == 0) Debug.LogWarning($"[TestSceneSetupTool] 사람 그림({PeopleSpriteFolder}/Npc_*.png)이 없어 임시 네모를 씁니다.");
    }
}
