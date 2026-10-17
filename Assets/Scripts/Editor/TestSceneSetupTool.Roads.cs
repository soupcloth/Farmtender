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

        // 차 모델: Assets/Sprites/Cars 아래 폴더마다 하나. 원본에는 첫 모델을 넣어 두고, 생성기가 차마다 무작위로 바꾼다
        List<RoadCarModel> carModels = LoadCarModels();
        if (carModels.Count > 0)
        {
            RoadCarModel first = carModels[0];
            sr.sprite = first.directionSprites[first.directionSprites.Length / 4]; // 위(북쪽)를 보는 그림
            sr.color = Color.white;
            RoadCarSprite carSprite = bodyObj.AddComponent<RoadCarSprite>();
            carSprite.SetModel(first);
            EditorUtility.SetDirty(carSprite);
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
        // 전조등: 날이 어두우면(DayNightCycle 밝기 0.7 미만) 켠다
        carSo.FindProperty("headlightBeam").objectReferenceValue = CreateHeadlightBeam(template.transform);
        carSo.FindProperty("headlightHit").objectReferenceValue = CreateHeadlightHit(template.transform);
        carSo.ApplyModifiedProperties();

        RoadCarSpawner spawner = graphObj.AddComponent<RoadCarSpawner>();
        SerializedObject so = new SerializedObject(spawner);
        so.FindProperty("carPrefab").objectReferenceValue = template;
        so.ApplyModifiedProperties();
        spawner.SetCarModels(carModels);
        EditorUtility.SetDirty(spawner);
    }

    // 차 모델 폴더: Assets/Sprites/Cars/모델이름/ 안에 방향별 그림 car_00.png부터 번호 순서대로와 car_positions.json.
    // 0번이 오른쪽(동쪽)을 보고, 번호가 늘수록 시계 반대 방향으로 돈다 (장 수는 파일 개수대로: 64장이면 5.625도 간격)
    private const string CarSpriteFolder = "Assets/Sprites/Cars";

    private static List<RoadCarModel> LoadCarModels()
    {
        List<RoadCarModel> models = new List<RoadCarModel>();
        if (System.IO.Directory.Exists(CarSpriteFolder))
        {
            string[] folders = System.IO.Directory.GetDirectories(CarSpriteFolder);
            System.Array.Sort(folders, System.StringComparer.Ordinal);
            foreach (string dir in folders)
            {
                RoadCarModel model = LoadCarModel(dir.Replace("\\", "/"));
                if (model != null) models.Add(model);
            }
        }

        if (models.Count == 0)
            Debug.LogWarning($"[TestSceneSetupTool] 차 모델 폴더({CarSpriteFolder}/모델이름/car_00.png ...)가 없어 네모 차를 씁니다.");
        else
            Debug.Log("[TestSceneSetupTool] 차 모델 " + models.Count + "개: " + string.Join(", ", models.ConvertAll(m => m.name)));
        return models;
    }

    // 폴더 하나를 차 모델로 읽는다. 그림이 4장보다 적거나 불러올 수 없으면 null
    private static RoadCarModel LoadCarModel(string folder)
    {
        List<string> paths = new List<string>();
        for (int i = 0; ; i++)
        {
            string path = $"{folder}/car_{i:00}.png";
            if (!System.IO.File.Exists(path)) break;
            paths.Add(path);
        }
        if (paths.Count < 4) return null;

        // 가져오기 설정(픽셀 아트, 16 PPU, 반투명 가장자리 정리, 피벗)은 CarSpriteImportProcessor가 맡는다.
        // 여기서는 피벗이 예전 값으로 남은 그림만 다시 가져온다 (씬을 만들 때마다 수십 장을 다시 가져오면 느리다)
        CarSpriteImportProcessor.CarPositions positions = CarSpriteImportProcessor.LoadPositions(folder);
        Vector2 ground = CarSpriteImportProcessor.GroundCenterPixels(positions);
        Sprite[] sprites = new Sprite[paths.Count];
        for (int i = 0; i < paths.Count; i++)
        {
            sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            if (sprites[i] == null || Vector2.Distance(sprites[i].pivot, ground) > 0.01f)
            {
                AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceUpdate);
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
            }
            if (sprites[i] == null)
            {
                Debug.LogWarning($"[TestSceneSetupTool] 차 그림을 불러오지 못해 이 모델을 뺍니다: {paths[i]}");
                return null;
            }
        }

        RoadCarModel model = new RoadCarModel
        {
            name = System.IO.Path.GetFileName(folder),
            directionSprites = sprites,
            groundCenterY = ground.y,
        };
        FillCarFramePoints(model, positions, folder);
        MeasureCarBody(model, positions, paths);
        Debug.Log($"[TestSceneSetupTool] 차 모델 {model.name}: 길이 {model.bodyLength:0.00}칸, 폭 {model.bodyWidth:0.00}칸");
        return model;
    }

    /// <summary>
    /// 차 모델의 크기(칸)를 잰다. 길이: 오른쪽을 보는 그림(0번)에서 바닥 중심부터 앞 범퍼까지의 거리 x 2 (json),
    /// json이 없으면 그 그림의 가로 폭. 폭: 위를 보는 그림에서 보이는 가로 폭에서 양쪽 테두리 1픽셀씩 빼고,
    /// 옆으로 튀어나온 바퀴·거울 몫으로 0.1칸을 더 뺀다 (차체 폭).
    /// </summary>
    private static void MeasureCarBody(RoadCarModel model, CarSpriteImportProcessor.CarPositions positions, List<string> paths)
    {
        const float ppu = 16f;
        const int outline = 1;
        int north = paths.Count / 4;

        float halfLength = 0f;
        if (positions != null)
        {
            Vector2 ground = CarSpriteImportProcessor.GroundCenterPixels(positions);
            foreach (CarSpriteImportProcessor.CarFrame frame in positions.frames)
            {
                if (frame.front_bumper_center == null || System.IO.Path.GetFileName(frame.file ?? "") != System.IO.Path.GetFileName(paths[0])) continue;
                halfLength = Mathf.Abs(frame.front_bumper_center.bottom_left_x - ground.x);
            }
        }
        if (halfLength <= 0f) halfLength = (OpaqueWidth(paths[0]) - 2 * outline) * 0.5f;
        float width = OpaqueWidth(paths[north]) - 2 * outline;

        // 0.05칸 단위로 맞춘다
        model.bodyLength = Mathf.Round(halfLength * 2f / ppu * 20f) / 20f;
        model.bodyWidth = Mathf.Round((width / ppu - 0.1f) * 20f) / 20f;
    }

    // PNG에서 보이는(반쯤 넘게 불투명한) 픽셀이 차지하는 가로 폭 (픽셀)
    private static int OpaqueWidth(string path)
    {
        Texture2D tex = new Texture2D(2, 2);
        try
        {
            if (!tex.LoadImage(System.IO.File.ReadAllBytes(path))) return 0;
            Color32[] pixels = tex.GetPixels32();
            int min = tex.width, max = -1;
            for (int y = 0; y < tex.height; y++)
                for (int x = 0; x < tex.width; x++)
                    if (pixels[y * tex.width + x].a >= 128) { min = Mathf.Min(min, x); max = Mathf.Max(max, x); }
            return max >= min ? max - min + 1 : 0;
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
    }

    /// <summary>
    /// 렌더할 때 함께 내보낸 car_positions.json에서 그림마다 깜빡이·앞 범퍼 자리를 읽어 모델에 넣는다.
    /// 자리는 차 바닥 중심(피벗)에서 본 픽셀로 바꿔 넣는다. 파일이 없거나 빠진 그림이 있으면 비워 두고, 그때는 모양 계산을 쓴다.
    /// </summary>
    private static void FillCarFramePoints(RoadCarModel model, CarSpriteImportProcessor.CarPositions positions, string folder)
    {
        int count = model.directionSprites.Length;
        model.leftIndicatorPoints = new Vector2[0];
        model.rightIndicatorPoints = new Vector2[0];
        model.frontBumperPoints = new Vector2[0];
        model.leftHeadlightPoints = new Vector2[0];
        model.rightHeadlightPoints = new Vector2[0];
        if (positions == null) return;

        Vector2 ground = CarSpriteImportProcessor.GroundCenterPixels(positions);
        Vector2[] left = new Vector2[count], right = new Vector2[count], bumper = new Vector2[count];
        Vector2[] leftLight = new Vector2[count], rightLight = new Vector2[count];
        bool[] filled = new bool[count];
        foreach (CarSpriteImportProcessor.CarFrame frame in positions.frames)
        {
            // 파일 이름(car_NN.png)의 번호로 그림을 찾는다
            int index;
            string number = System.IO.Path.GetFileNameWithoutExtension(frame.file ?? "").Replace("car_", "");
            if (!int.TryParse(number, out index) || index < 0 || index >= count) continue;
            if (frame.left_indicator == null || frame.right_indicator == null || frame.front_bumper_center == null) continue;

            left[index] = ToPoint(frame.left_indicator, ground);
            right[index] = ToPoint(frame.right_indicator, ground);
            bumper[index] = ToPoint(frame.front_bumper_center, ground);
            // 전조등 자리가 json에 없으면 깜빡이 자리를 쓴다 (둘 다 앞 모서리)
            leftLight[index] = frame.left_headlight != null && frame.left_headlight.visible ? ToPoint(frame.left_headlight, ground) : left[index];
            rightLight[index] = frame.right_headlight != null && frame.right_headlight.visible ? ToPoint(frame.right_headlight, ground) : right[index];
            filled[index] = true;
        }

        foreach (bool f in filled)
        {
            if (f) continue;
            Debug.LogWarning($"[TestSceneSetupTool] {folder}/{CarSpriteImportProcessor.PositionsFileName}에 빠진 그림이 있어 깜빡이 자리를 계산으로 정합니다.");
            return;
        }
        model.leftIndicatorPoints = left;
        model.rightIndicatorPoints = right;
        model.frontBumperPoints = bumper;
        model.leftHeadlightPoints = leftLight;
        model.rightHeadlightPoints = rightLight;
    }

    private static Vector2 ToPoint(CarSpriteImportProcessor.CarPoint point, Vector2 ground)
    {
        return new Vector2(point.bottom_left_x - ground.x, point.bottom_left_y - ground.y);
    }

    /// <summary>
    /// 빛이 모든 정렬 레이어의 그림을 비추게 한다. 꺼 둔 오브젝트(차 원본) 안에서 만든 Light2D는 Unity가 이 목록을 채우지 않아
    /// 아무것도 비추지 않으므로 직접 채운다.
    /// </summary>
    private static void LightAllSortingLayers(UnityEngine.Rendering.Universal.Light2D light)
    {
        SortingLayer[] all = SortingLayer.layers;
        int[] ids = new int[all.Length];
        for (int i = 0; i < all.Length; i++) ids[i] = all[i].id;
        light.targetSortingLayers = ids;
        EditorUtility.SetDirty(light);
    }

    // 전조등 빛의 원본: 바닥에 까는 노란 빛 그림. 조명(Light2D)이 아니라 그림이라, 도로 표시 바로 위·모든 차와 사람 아래에 그려진다.
    // 차 그림이 위를 덮으므로 차체에 가려지는 부분은 어느 방향에서든 자연스럽게 가려진다 (조명은 위의 차 그림까지 비춰서 어색했다).
    // 꺼 둔 상태로 차 원본 안에 둔다. 차가 전조등을 켤 때 복사해 차 그림의 앞 범퍼 밑 바닥에 붙인다
    private static GameObject CreateHeadlightBeam(Transform parent)
    {
        GameObject beam = new GameObject("Headlight_Beam");
        beam.transform.SetParent(parent, false);
        SpriteRenderer sr = beam.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateHeadlightConeSprite();
        sr.color = new Color(1f, 0.85f, 0.4f, 0.5f); // 노란빛, 밤 어둠 위에 반투명하게 얹힌다
        sr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat"); // 밤 조명에 어두워지지 않게
        sr.sortingOrder = 2; // 도로·횡단보도(1) 위, 차와 사람(5) 아래
        beam.SetActive(false);
        return beam;
    }

    // 전조등 빛이 닿은 사람·차를 비추는 작은 노란 조명의 원본 (꺼 둔 상태로 차 원본 안에 둔다)
    private static GameObject CreateHeadlightHit(Transform parent)
    {
        GameObject hit = new GameObject("Headlight_Hit");
        hit.transform.SetParent(parent, false);
        UnityEngine.Rendering.Universal.Light2D light = hit.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
        light.color = new Color(1f, 0.85f, 0.45f);
        light.intensity = 0.9f;
        light.pointLightInnerRadius = 0.2f;
        light.pointLightOuterRadius = 1.3f;
        light.shadowsEnabled = false;
        LightAllSortingLayers(light);
        hit.SetActive(false);
        return hit;
    }

    private const string HeadlightConePath = SpriteFolder + "/Headlight_Cone.png";

    /// <summary>
    /// 전조등 빛 모양 그림 (32 PPU, 픽셀 그대로). 아래 가운데가 범퍼 밑 바닥이고 위쪽이 차의 앞이다.
    /// 범퍼 폭(약 1.4칸)에서 시작해 5.5칸 앞에서 4칸 폭으로 넓어지고 끝은 둥글다. 밝기는 5단계로 끊어 픽셀풍으로 흐려진다.
    /// </summary>
    private static Sprite GetOrCreateHeadlightConeSprite()
    {
        EnsureFolder(SpriteFolder);
        const int ppu = 32, width = 128, height = 176, nearWidth = 45;
        byte[] levels = { 255, 205, 155, 100, 55 };
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float cx = x + 0.5f - width * 0.5f, cy = y + 0.5f;
                float half = nearWidth * 0.5f + (width - nearWidth) * 0.5f * (cy / height); // 이 높이에서 빛의 반폭 (픽셀)
                float r = Mathf.Sqrt(cx * cx * 0.72f + cy * cy) / height;                    // 범퍼에서의 거리 (끝을 둥글게)
                byte level = 0;
                if (Mathf.Abs(cx) <= half && r <= 1f)
                {
                    // 범퍼에서 멀어질수록 한 단계씩 어둡게, 옆 가장자리 4픽셀은 한 단계 더 어둡게, 끝은 가장 어둡게
                    int band = Mathf.Min(4, (int)(r * 5f));
                    if (Mathf.Abs(cx) > half - 4f) band = Mathf.Min(4, band + 1);
                    if (r > 0.94f) band = 4;
                    level = levels[band];
                }
                pixels[y * width + x] = new Color32(level, level, level, level);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        SaveTextureAsSprite(tex, HeadlightConePath, ppu);

        // 피벗: 아래 가운데 (범퍼 자리에서 시작한다). 한 장짜리 그림으로 가져와야 피벗이 적용된다
        // (여러 장 묶음(Multiple)으로 가져오면 피벗이 그림 가운데가 되어 빛의 절반이 차 위로 덮인다)
        TextureImporter importer = AssetImporter.GetAtPath(HeadlightConePath) as TextureImporter;
        if (importer != null)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            settings.alphaIsTransparency = true;
            importer.SetTextureSettings(settings);
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(HeadlightConePath);
    }

    // 깜빡이 빛의 원본 (꺼 둔 상태로 차 원본 안에 둔다. 차가 깜빡이를 만들 때 복사해 붙인다)
    private static GameObject CreateBlinkerGlow(Transform parent)
    {
        GameObject glow = new GameObject("Blinker_Glow");
        glow.transform.SetParent(parent, false);
        UnityEngine.Rendering.Universal.Light2D light = glow.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
        light.color = new Color(1f, 0.65f, 0.15f);
        light.intensity = 0.35f;            // 밤에도 차체와 바로 옆 바닥만 은은하게 물들일 정도
        light.pointLightInnerRadius = 0.2f;
        light.pointLightOuterRadius = 1.4f;
        light.shadowsEnabled = false;
        LightAllSortingLayers(light);
        glow.SetActive(false);
        return glow;
    }
}
