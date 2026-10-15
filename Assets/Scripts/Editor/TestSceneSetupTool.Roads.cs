using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 도로 지도(RoadGraph) 생성 코드. 차가 따라갈 차선과 교차로 연결을 도로 배치로부터 만든다.
// 맵을 넓힐 때는 여기에 AddRoad만 추가하면 된다 (교차로와 회전 길은 알아서 만들어진다).
public static partial class TestSceneSetupTool
{
    // 도로 배치: 중심선이 (0.5, 0.5)에서 만나는 세로·가로 도로. 폭 5칸(차선 2개), 맵 끝(±40)까지.
    private const float RoadCenter = 0.5f;
    private const float RoadEnd = 40f;

    /// <summary>
    /// 도로 지도를 만들어 씬에 넣는다. 만든 뒤 지도가 제대로 이어졌는지 확인해 콘솔에 적는다.
    /// 씬 화면에서 Road_Graph 오브젝트의 기즈모로 차선과 지점을 볼 수 있다.
    /// </summary>
    private static void BuildRoadGraph(Transform parent)
    {
        GameObject graphObj = new GameObject("Road_Graph");
        graphObj.transform.SetParent(parent);
        graphObj.transform.position = Vector3.zero;
        RoadGraph graph = graphObj.AddComponent<RoadGraph>();

        RoadGraphBuilder builder = new RoadGraphBuilder();
        builder.AddRoad(new Vector2(RoadCenter, -RoadEnd), new Vector2(RoadCenter, RoadEnd));  // 세로 도로 (남 → 북)
        builder.AddRoad(new Vector2(-RoadEnd, RoadCenter), new Vector2(RoadEnd, RoadCenter));  // 가로 도로 (서 → 동)

        // 펍 주차장으로 드나드는 자리 (가로 도로의 서쪽 구간). 주차장 안쪽 길은 아직 지도에 넣지 않았다
        PubParkingManager parking = Object.FindAnyObjectByType<PubParkingManager>();
        if (parking != null && parking.entranceNode != null && parking.exitNode != null)
        {
            builder.AddAccess(new Vector2(parking.entranceNode.position.x, RoadCenter), RoadAccessKind.PubEntrance);
            builder.AddAccess(new Vector2(parking.exitNode.position.x, RoadCenter), RoadAccessKind.PubExit);
        }
        else
        {
            Debug.LogWarning("도로 지도: 펍 주차장을 찾지 못해 드나드는 자리를 넣지 못했습니다.");
        }

        builder.BuildInto(graph);

        string report;
        if (graph.Validate(out report)) Debug.Log("도로 지도를 만들었습니다. " + report);
        else Debug.LogError("도로 지도에 문제가 있습니다. " + report);

        BuildRoadCarSpawner(parent, graphObj);
    }

    /// <summary>
    /// 차의 원본(꺼 둔 상태)과 차 생성기를 만든다. 생성기는 도로 지도의 진입 지점마다 차를 만들어 목적지로 보낸다.
    /// </summary>
    private static void BuildRoadCarSpawner(Transform parent, GameObject graphObj)
    {
        GameObject template = new GameObject("RoadCar_Prefab");
        template.transform.SetParent(parent);
        template.SetActive(false);

        // 차 오브젝트는 배율 1로 두고 충돌 상자만 차 크기(폭 1.5, 길이 2.5)로 만든다.
        // 그림은 자식(Body)에 따로 둔다: 차는 회전하지만 방향별 그림은 돌리지 않고 골라 바꾼다 (RoadCarSprite)
        BoxCollider2D col = template.AddComponent<BoxCollider2D>();
        col.size = new Vector2(1.5f, 2.5f);

        GameObject bodyObj = new GameObject("Body");
        bodyObj.transform.SetParent(template.transform, false);
        SpriteRenderer sr = bodyObj.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 5;

        Sprite[] carSprites = LoadCarDirectionSprites();
        if (carSprites != null)
        {
            sr.sprite = carSprites[carSprites.Length / 4]; // 위(북쪽)를 보는 그림
            sr.color = Color.white;
            RoadCarSprite carSprite = bodyObj.AddComponent<RoadCarSprite>();
            SerializedObject spriteSo = new SerializedObject(carSprite);
            SerializedProperty list = spriteSo.FindProperty("directionSprites");
            list.arraySize = carSprites.Length;
            for (int i = 0; i < carSprites.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = carSprites[i];
            spriteSo.ApplyModifiedProperties();
        }
        else
        {
            // 차 그림이 없으면 예전처럼 파란 네모 (차와 함께 돈다)
            sr.sprite = GetOrCreateSquareSprite();
            sr.color = new Color(0.2f, 0.4f, 0.8f);
            bodyObj.transform.localScale = new Vector3(1.5f, 2.5f, 1f);
        }

        Rigidbody2D rb = template.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        RoadCar roadCar = template.AddComponent<RoadCar>();
        SerializedObject carSo = new SerializedObject(roadCar);
        carSo.FindProperty("lampSprite").objectReferenceValue = GetOrCreateSquareSprite();
        carSo.ApplyModifiedProperties();

        RoadCarSpawner spawner = graphObj.AddComponent<RoadCarSpawner>();
        SerializedObject so = new SerializedObject(spawner);
        so.FindProperty("carPrefab").objectReferenceValue = template;
        so.ApplyModifiedProperties();
    }

    // 방향별 차 그림: Assets/Sprites/Cars/car_00.png부터 번호 순서대로.
    // 0번이 오른쪽(동쪽)을 보고, 번호가 늘수록 시계 반대 방향으로 돈다 (32장이면 11.25도 간격)
    private const string CarSpriteFolder = "Assets/Sprites/Cars";
    private const int CarSpritePixelsPerUnit = 16; // 캐릭터와 같은 픽셀 밀도 (80x80 그림 = 5칸, 옆모습 차 길이 약 3.5칸)

    private static Sprite[] LoadCarDirectionSprites()
    {
        List<string> paths = new List<string>();
        for (int i = 0; ; i++)
        {
            string path = $"{CarSpriteFolder}/car_{i:00}.png";
            if (!System.IO.File.Exists(path)) break;
            paths.Add(path);
        }
        if (paths.Count < 4)
        {
            Debug.LogWarning($"[TestSceneSetupTool] 방향별 차 그림이 없어 네모 차를 씁니다: {CarSpriteFolder}/car_00.png ...");
            return null;
        }

        Sprite[] sprites = new Sprite[paths.Count];
        for (int i = 0; i < paths.Count; i++)
        {
            AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(paths[i]) as TextureImporter;
            if (importer != null)
            {
                // 픽셀 그대로 보이게 (보간하지 않고, 압축하지 않는다)
                bool changed = importer.textureType != TextureImporterType.Sprite
                    || importer.spriteImportMode != SpriteImportMode.Single
                    || !Mathf.Approximately(importer.spritePixelsPerUnit, CarSpritePixelsPerUnit)
                    || importer.filterMode != FilterMode.Point
                    || importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.Uncompressed;
                if (changed)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = CarSpritePixelsPerUnit;
                    importer.filterMode = FilterMode.Point;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = false; // 반투명 가장자리는 CarSpriteImportProcessor가 정리한다
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            if (sprites[i] == null)
            {
                Debug.LogWarning($"[TestSceneSetupTool] 차 그림을 불러오지 못했습니다: {paths[i]}");
                return null;
            }
        }
        return sprites;
    }
}
