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
        sr.spriteSortPoint = SpriteSortPoint.Pivot; // 앞뒤 정렬은 차 바닥 중심(피벗)으로 (플레이어 발밑과 같은 방식)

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
            FillCarFramePoints(spriteSo, carSprites.Length);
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
        // 깜빡이는 조명을 받지 않는 재질로 늘 밝게, 켜질 때는 작은 주황 빛이 차체와 땅을 물들인다
        carSo.FindProperty("lampMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
        carSo.FindProperty("blinkerColor").colorValue = new Color(1f, 0.9f, 0.45f, 1f); // 아주 밝은 노란빛 (빛 번짐이 주황을 더한다)
        carSo.FindProperty("blinkerGlow").objectReferenceValue = CreateBlinkerGlow(template.transform);
        carSo.ApplyModifiedProperties();

        RoadCarSpawner spawner = graphObj.AddComponent<RoadCarSpawner>();
        SerializedObject so = new SerializedObject(spawner);
        so.FindProperty("carPrefab").objectReferenceValue = template;
        so.ApplyModifiedProperties();
    }

    // 방향별 차 그림: Assets/Sprites/Cars/car_00.png부터 번호 순서대로.
    // 0번이 오른쪽(동쪽)을 보고, 번호가 늘수록 시계 반대 방향으로 돈다 (장 수는 파일 개수대로: 64장이면 5.625도 간격)
    private const string CarSpriteFolder = "Assets/Sprites/Cars";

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

        // 가져오기 설정(픽셀 아트, 16 PPU, 반투명 가장자리 정리)은 CarSpriteImportProcessor가 맡는다.
        // 여기서 다시 가져오지 않는다 (씬을 만들 때마다 수십 장을 다시 가져오면 느리다)
        Vector2 ground = CarSpriteImportProcessor.GroundCenterPixels(CarSpriteImportProcessor.LoadPositions());
        Sprite[] sprites = new Sprite[paths.Count];
        for (int i = 0; i < paths.Count; i++)
        {
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            // 가져오기 설정이 바뀌기 전에 가져온 그림(피벗이 다름)만 다시 가져온다
            if (sprites[i] == null || Vector2.Distance(sprites[i].pivot, ground) > 0.01f)
            {
                AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceUpdate);
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            }
            if (sprites[i] == null)
            {
                Debug.LogWarning($"[TestSceneSetupTool] 차 그림을 불러오지 못했습니다: {paths[i]}");
                return null;
            }
        }
        return sprites;
    }

    /// <summary>
    /// 렌더할 때 함께 내보낸 car_positions.json에서 그림마다 깜빡이·앞 범퍼 자리를 읽어 RoadCarSprite에 넣는다.
    /// 자리는 차 바닥 중심(피벗)에서 본 픽셀로 바꿔 넣는다. 파일이 없거나 장 수가 다르면 비워 두고, 그때는 모양 계산을 쓴다.
    /// </summary>
    private static void FillCarFramePoints(SerializedObject spriteSo, int spriteCount)
    {
        CarSpriteImportProcessor.CarPositions positions = CarSpriteImportProcessor.LoadPositions();
        Vector2[] left = new Vector2[spriteCount], right = new Vector2[spriteCount], bumper = new Vector2[spriteCount];
        bool ok = positions != null;
        if (ok)
        {
            Vector2 ground = CarSpriteImportProcessor.GroundCenterPixels(positions);
            spriteSo.FindProperty("groundCenterY").floatValue = ground.y;

            bool[] filled = new bool[spriteCount];
            foreach (CarSpriteImportProcessor.CarFrame frame in positions.frames)
            {
                // 파일 이름(car_NN.png)의 번호로 그림을 찾는다
                int index;
                string number = System.IO.Path.GetFileNameWithoutExtension(frame.file ?? "").Replace("car_", "");
                if (!int.TryParse(number, out index) || index < 0 || index >= spriteCount) continue;
                if (frame.left_indicator == null || frame.right_indicator == null || frame.front_bumper_center == null) continue;

                left[index] = ToPoint(frame.left_indicator, ground);
                right[index] = ToPoint(frame.right_indicator, ground);
                bumper[index] = ToPoint(frame.front_bumper_center, ground);
                filled[index] = true;
            }
            foreach (bool f in filled) ok &= f;
            if (!ok) Debug.LogWarning($"[TestSceneSetupTool] {CarSpriteImportProcessor.PositionsPath}에 빠진 그림이 있어 깜빡이 자리를 계산으로 정합니다.");
        }

        SetVectorArray(spriteSo.FindProperty("leftIndicatorPoints"), ok ? left : new Vector2[0]);
        SetVectorArray(spriteSo.FindProperty("rightIndicatorPoints"), ok ? right : new Vector2[0]);
        SetVectorArray(spriteSo.FindProperty("frontBumperPoints"), ok ? bumper : new Vector2[0]);
    }

    private static Vector2 ToPoint(CarSpriteImportProcessor.CarPoint point, Vector2 ground)
    {
        return new Vector2(point.bottom_left_x - ground.x, point.bottom_left_y - ground.y);
    }

    private static void SetVectorArray(SerializedProperty property, Vector2[] values)
    {
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).vector2Value = values[i];
    }

    // 깜빡이 빛의 원본 (꺼 둔 상태로 차 원본 안에 둔다. 차가 깜빡이를 만들 때 복사해 붙인다)
    private static GameObject CreateBlinkerGlow(Transform parent)
    {
        GameObject glow = new GameObject("Blinker_Glow");
        glow.transform.SetParent(parent, false);
        UnityEngine.Rendering.Universal.Light2D light = glow.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
        light.color = new Color(1f, 0.65f, 0.15f);
        light.intensity = 10f;
        light.pointLightInnerRadius = 0.5f;
        light.pointLightOuterRadius = 2.2f;
        light.shadowsEnabled = false;
        glow.SetActive(false);
        return glow;
    }
}
