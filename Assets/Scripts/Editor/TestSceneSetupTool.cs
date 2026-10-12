using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Tilemaps;

/// <summary>
/// 메뉴 'Tools > Farmtender > Setup Test Scene' 을 통해
/// 테스트에 필요한 오브젝트, 레이어, ScriptableObject를 원클릭으로 자동 생성하는 에디터 툴입니다.
/// </summary>
public static partial class TestSceneSetupTool
{
    private const string InteractableLayerName = "Interactable";
    private const string WheatAssetPath = "Assets/Resources/Items/Item_Wheat.asset";

    private static readonly string[] CleanupTargets = { "Floor", "Grid", "Player", "Harvest_Wheat", "InventoryManager", "HUD_Canvas", "FarmingManager", "TileIndicator", "Map_Bounds", "Managers", "GameManagers", "PauseManager", "Pub_Exterior", "Pub_Interior", "Brewery_Basement", "CarSystem", "CanadaGeese_Flock" };

    // ── 생성형 테스트 씬 ────────────────────────────────────────────
    // [변경] 예전에는 "Setup Test Scene (전체)"가 git에 올라가는 SampleScene.unity를 열어
    // 그 안의 오브젝트를 지우고 다시 만든 뒤 그 파일에 저장했다. 이 방식은 실행할 때마다
    // 모든 오브젝트의 fileID가 새로 정해져 씬 파일 전체가 바뀌는 탓에, 컴퓨터 두 대에서
    // 각각 돌리면 병합 때마다 SampleScene.unity가 통째로 충돌했다.
    // 이제 이 도구는 항상 아래 경로에 "새 씬"을 만들어 저장한다. 이 폴더는 .gitignore
    // 대상이므로(코드로 언제든 다시 만들 수 있는 결과물) 커밋/충돌 대상에서 빠진다.
    public const string GeneratedSceneDir = "Assets/Scenes/Generated";
    public const string TestSceneName = "TestScene";
    public const string TestScenePath = GeneratedSceneDir + "/" + TestSceneName + ".unity";

    // 생성 씬의 .meta guid를 고정해 두면 Build Settings(ProjectSettings/EditorBuildSettings.asset,
    // git 추적 대상)에 기록되는 guid가 모든 컴퓨터에서 같아져 그 파일도 충돌하지 않는다.
    private const string TestSceneMetaGuid = "5e7b3c1a9d4f4e28a6c0b1d2e3f40516";

    [MenuItem("Tools/Farmtender/Setup Test Scene (전체)")]
    public static void SetupTestScene()
    {
        // 열려 있는 씬에 저장 안 된 변경이 있으면 먼저 물어본다.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        // 어떤 씬이 열려 있든(메인메뉴, 실제 게임 씬 등) 그 씬은 건드리지 않고,
        // 카메라/조명만 있는 빈 새 씬에서 처음부터 생성한다.
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // [Fix] 기본 새 씬에는 3D용 Directional Light만 있고 Global Light 2D가 없어,
        // URP 2D 렌더러에서 월드(스프라이트/타일맵)가 전부 검게 나왔다. 2D 전역 조명을 추가한다.
        CreateGlobalLight2D();

        int interactableLayer = RegisterLayerIfMissing(InteractableLayerName);
        if (interactableLayer == -1)
        {
            Debug.LogError("빈 유저 레이어 슬롯이 없어 'Interactable' 레이어를 등록할 수 없습니다.");
            return;
        }

        TileIndicator indicator = CreateFarmingEnvironment();
        GameObject player = CreatePlayer(interactableLayer, indicator);
        SetupMainCamera(player);
        SetupPubArea(player);
        
        ItemData wheatItem = GetOrCreateWheatAsset();
        ItemData hopItem = GetOrCreateHopAsset();
        CreateInventoryManager(wheatItem, hopItem);
        CreateTimeManager(); // 새로 추가된 시간 매니저
        
        // CreateHarvestWheat(wheatItem, interactableLayer); // 더 이상 들판에 밀을 생성하지 않음
        CreateHUDCanvas();
        CreateCarSystem();

        CreateEnterWaypointGroups();
        InjectWaypointsToPubManager();

        // 생성한 씬을 git 추적 대상이 아닌 Generated 폴더에 저장하고 Build Settings에 등록한다.
        SaveGeneratedTestScene();
        RegisterTestSceneInBuildSettings();

        Debug.Log($"테스트 씬 자동 세팅 완료! ({TestScenePath}) Play 버튼을 눌러 테스트하세요. 이 씬은 git에 올라가지 않습니다.");
    }

    private static void CreateGlobalLight2D()
    {
        // 2D 렌더러에서 쓸모없는 기본 Directional Light는 제거
        Light[] defaultLights = Object.FindObjectsByType<Light>();
        foreach (Light l in defaultLights)
        {
            if (l.type == LightType.Directional) Object.DestroyImmediate(l.gameObject);
        }

        GameObject globalObj = new GameObject("Global Light 2D");
        UnityEngine.Rendering.Universal.Light2D globalLight = globalObj.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        globalLight.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Global;
        globalLight.intensity = OutdoorLightIntensity; // 메인맵은 원래대로 밝게 (낮/밤은 나중에 컨트롤러가 조절)
        globalLight.color = Color.white;

        // 펍 실내와 지하 양조장 안에서만 전역 조명을 낮춘다 (TestSceneSetupTool.Lighting.cs)
        SetupAreaLighting(globalObj, globalLight);
    }

    /// <summary>
    /// 현재 열려 있는(방금 생성한) 씬을 Generated 폴더의 TestScene.unity로 저장합니다.
    /// .meta guid를 고정값으로 먼저 만들어 두어 컴퓨터마다 Build Settings의 guid가 달라지지 않게 합니다.
    /// </summary>
    private static void SaveGeneratedTestScene()
    {
        if (!AssetDatabase.IsValidFolder(GeneratedSceneDir))
        {
            AssetDatabase.CreateFolder("Assets/Scenes", "Generated");
        }

        string metaPath = TestScenePath + ".meta";
        if (!System.IO.File.Exists(metaPath))
        {
            System.IO.File.WriteAllText(metaPath,
                "fileFormatVersion: 2\n" +
                "guid: " + TestSceneMetaGuid + "\n" +
                "DefaultImporter:\n" +
                "  externalObjects: {}\n" +
                "  userData: \n" +
                "  assetBundleName: \n" +
                "  assetBundleVariant: \n");
        }

        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), TestScenePath);
    }

    /// <summary>
    /// Build Settings를 [MainMenuScene, TestScene] 순서로 맞춥니다.
    /// 옛 SampleScene 항목과 중복 항목은 제거합니다.
    /// </summary>
    private static void RegisterTestSceneInBuildSettings()
    {
        const string mainMenuPath = "Assets/Scenes/MainMenuScene.unity";
        const string legacyGameScenePath = "Assets/Scenes/SampleScene.unity";

        var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();

        if (System.IO.File.Exists(mainMenuPath))
            scenes.Add(new EditorBuildSettingsScene(mainMenuPath, true));

        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.path == mainMenuPath || s.path == legacyGameScenePath || s.path == TestScenePath) continue;
            scenes.Add(s);
        }

        scenes.Add(new EditorBuildSettingsScene(TestScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    [MenuItem("Tools/Farmtender/Create Test Scene")]
    public static void CreateTestScene()
    {
        int interactableLayer = RegisterLayerIfMissing(InteractableLayerName);
        if (interactableLayer == -1)
        {
            Debug.LogError("빈 유저 레이어 슬롯이 없어 'Interactable' 레이어를 등록할 수 없습니다.");
            return;
        }

        TileIndicator indicator = CreateFarmingEnvironment();
        GameObject player = CreatePlayer(interactableLayer, indicator);
        SetupMainCamera(player);
        SetupPubArea(player);
        
        ItemData wheatItem = GetOrCreateWheatAsset();
        ItemData hopItem = GetOrCreateHopAsset();
        CreateInventoryManager(wheatItem, hopItem);
        CreateTimeManager();
        
        // CreateHarvestWheat(wheatItem, interactableLayer); // 더 이상 들판에 밀을 생성하지 않음
        CreateHUDCanvas();
        CreateCarSystem();

        InjectWaypointsToPubManager();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("테스트 오브젝트 생성 완료!");
    }

    [MenuItem("Tools/Farmtender/Delete Test Scene")]
    public static void DeleteTestScene()
    {
        CleanupExistingObjects();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("테스트 오브젝트 삭제 완료!");
    }

    // 예전에 SampleScene에 손으로 배치했던 펍 진입 웨이포인트 좌표(월드 좌표).
    // 생성 씬은 매번 빈 씬에서 시작하므로 여기서 코드로 다시 만든다. 위치를 바꾸려면 이 표를 수정한다.
    private static readonly (string group, (string name, Vector2 pos)[] points)[] EnterWaypointData =
    {
        ("EnterWaypoints_group_Left", new[]
        {
            ("WP_1_Start",  new Vector2(-3f,    1.79f)),
            ("WP_2_Start",  new Vector2(-4.47f, 3.32f)),
            ("WP_3_Corner", new Vector2(-4.96f, 5.57f)),
            ("WP_4_Corner", new Vector2(-5f,    9.18f)),
            ("WP_5_Aisle",  new Vector2(-5.02f, 14.61f)),
        }),
        ("EnterWaypoints_group_Right", new[]
        {
            ("WP_1_Start",  new Vector2(-7.04f, -0.24f)),
            ("WP_2_Start",  new Vector2(-5.76f, 1.07f)),
            ("WP_3_Corner", new Vector2(-5.08f, 3.4f)),
            ("WP_4_Corner", new Vector2(-5.03f, 5.01f)),
            ("WP_5_Aisle",  new Vector2(-5.02f, 14.6f)),
        }),
        ("EnterWaypoints_group_North", new[]
        {
            ("WP_1_Start",  new Vector2(-1.01f, 3.35f)),
            ("WP_2_Start",  new Vector2(-2.49f, 1.85f)),
            ("WP_3_Corner", new Vector2(-3.82f, 1.85f)),
            ("WP_4_Corner", new Vector2(-4.94f, 4.67f)),
            ("WP_5_Aisle",  new Vector2(-5.02f, 14.6f)),
        }),
    };

    private static void CreateEnterWaypointGroups()
    {
        foreach (var (group, points) in EnterWaypointData)
        {
            if (GameObject.Find(group) != null) continue; // 이미 있으면(손으로 배치한 경우) 건드리지 않음

            GameObject groupObj = new GameObject(group);
            groupObj.transform.position = Vector3.zero;
            foreach (var (name, pos) in points)
            {
                GameObject wp = new GameObject(name);
                wp.transform.SetParent(groupObj.transform, false);
                wp.transform.position = new Vector3(pos.x, pos.y, 0f);
            }
        }
    }

    private static void InjectWaypointsToPubManager()
    {
        PubParkingManager pubManager = Object.FindAnyObjectByType<PubParkingManager>();
        if (pubManager == null) return;

        Transform[] FindWaypoints(string groupName)
        {
            GameObject group = GameObject.Find(groupName);
            if (group == null)
            {
                Debug.LogWarning($"[TestSceneSetupTool] 씬에서 '{groupName}' 그룹을 찾지 못해 웨이포인트를 주입할 수 없습니다.");
                return null;
            }

            int childCount = group.transform.childCount;
            Transform[] wps = new Transform[childCount];
            for (int i = 0; i < childCount; i++)
            {
                wps[i] = group.transform.GetChild(i);
            }
            return wps;
        }

        Transform[] leftWaypoints = FindWaypoints("EnterWaypoints_group_Left");
        Transform[] rightWaypoints = FindWaypoints("EnterWaypoints_group_Right");
        Transform[] northWaypoints = FindWaypoints("EnterWaypoints_group_North");

        if (northWaypoints == null)
        {
            Debug.LogError("[SetupTool] EnterWaypoints_group_North 폴더를 하이어라키에서 찾을 수 없습니다! 이름을 확인하세요.");
        }

        pubManager.SetEnterWaypoints(leftWaypoints, rightWaypoints, northWaypoints);
        Debug.Log("PubParkingManager에 씬에 배치된 좌/우/북측 웨이포인트를 성공적으로 주입했습니다.");
    }

    // ═══════════════════════════════════════════════════════════
    //  기존 오브젝트 클린업
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// 씬에 이미 존재하는 테스트 오브젝트들을 찾아 제거합니다.
    /// 메뉴를 여러 번 실행해도 중복 생성되지 않도록 보장합니다.
    /// </summary>
    private static void CleanupExistingObjects()
    {
        int destroyedCount = 0;

        // 비활성 오브젝트까지 포함하여 씬 전체를 1회만 탐색
        GameObject[] allObjects = GameObject.FindObjectsByType<GameObject>(FindObjectsInactive.Include);

        foreach (GameObject go in allObjects)
        {
            if (go != null && System.Array.IndexOf(CleanupTargets, go.name) >= 0)
            {
                Object.DestroyImmediate(go);
                destroyedCount++;
            }
        }

        if (destroyedCount > 0)
        {
            Debug.Log($"기존 테스트 오브젝트 {destroyedCount}개를 정리했습니다.");
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  레이어 등록
    // ═══════════════════════════════════════════════════════════

    private static int RegisterLayerIfMissing(string layerName)
    {
        // 이미 존재하면 해당 인덱스 반환
        int existing = LayerMask.NameToLayer(layerName);
        if (existing != -1) return existing;

        // TagManager에서 빈 슬롯을 찾아 등록 (유저 레이어: 인덱스 6~31)
        SerializedObject tagManager = new SerializedObject(
            AssetDatabase.LoadMainAssetAtPath("ProjectSettings/TagManager.asset"));
        SerializedProperty layersProp = tagManager.FindProperty("layers");

        for (int i = 6; i < layersProp.arraySize; i++)
        {
            SerializedProperty slot = layersProp.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(slot.stringValue))
            {
                slot.stringValue = layerName;
                tagManager.ApplyModifiedProperties();
                Debug.Log($"레이어 '{layerName}'을(를) 슬롯 {i}에 등록했습니다.");
                return i;
            }
        }

        return -1;
    }

    // ═══════════════════════════════════════════════════════════
    //  Tilemap 생성
    // ═══════════════════════════════════════════════════════════

    private static TileIndicator CreateFarmingEnvironment()
    {
        // 1. Grid 생성
        GameObject gridObj = new GameObject("Grid");
        Grid grid = gridObj.AddComponent<Grid>();
        grid.cellSize = new Vector3(1f, 1f, 1f);

        // 2. Ground_Tilemap 생성
        GameObject groundObj = new GameObject("Ground_Tilemap");
        groundObj.transform.SetParent(gridObj.transform, false);
        Tilemap groundTilemap = groundObj.AddComponent<Tilemap>();
        TilemapRenderer groundTr = groundObj.AddComponent<TilemapRenderer>();
        groundTr.sortingOrder = -10; // 바닥 역할

        // 3. Crop_Tilemap 생성
        GameObject cropObj = new GameObject("Crop_Tilemap");
        cropObj.transform.SetParent(gridObj.transform, false);
        Tilemap cropTilemap = cropObj.AddComponent<Tilemap>();
        TilemapRenderer cropTr = cropObj.AddComponent<TilemapRenderer>();
        cropTr.sortingOrder = -9; // 바닥 바로 위 경작지 역할

        // 4. 타일 에셋 로드 및 페인팅
        Tile grassTile = GetOrCreateTile("GrassTile", new Color(0.3f, 0.7f, 0.3f)); // 초록색 (경작가능)
        Tile dirtTile = GetOrCreateTile("DirtTile", new Color(0.5f, 0.35f, 0.15f)); // 갈색 (경작결과)
        Tile pathTile = GetOrCreateTile("PathTile", new Color(0.6f, 0.6f, 0.6f)); // 회색 (경작불가)

        for (int x = -40; x <= 40; x++)
        {
            for (int y = -40; y <= 40; y++)
            {
                // 십자(Cross) 모양 길: 두께 5칸 (-2, -1, 0, 1, 2)
                bool isMainPath = (x >= -2 && x <= 2) || (y >= -2 && y <= 2);
                
                // 집터 주변 3칸 반경 도로 + 위쪽 주차장 공간
                // 건물 실제 영역 (가로 12, 세로 9, 중심 -13, 9.5)
                // 좌우: -19 ~ -7, 상하: 5 ~ 14 (위로 3칸 이동)
                // 1) 건물 아래까지 흙길로 덮음.
                // 2) 펍 위쪽 주차장 공간 넉넉히 확보 (Y 27까지 연장).
                bool isPubArea = (x >= -23 && x <= -4 && y >= 2 && y <= 27);

                if (isMainPath || isPubArea)
                {
                    groundTilemap.SetTile(new Vector3Int(x, y, 0), pathTile);
                }
                else
                {
                    groundTilemap.SetTile(new Vector3Int(x, y, 0), grassTile);
                }
            }
        }

        // 5. TileIndicator 생성
        GameObject indicatorObj = new GameObject("TileIndicator");
        TileIndicator indicator = indicatorObj.AddComponent<TileIndicator>();
        
        // 인디케이터 시각적 표현 (노란색 50% 투명도)
        GameObject indicatorVisual = CreateQuadSprite("Visual");
        indicatorVisual.transform.SetParent(indicatorObj.transform, false);
        SpriteRenderer indSr = indicatorVisual.GetComponent<SpriteRenderer>();
        indSr.color = new Color(1f, 1f, 0f, 0.5f);
        indSr.sortingOrder = 10; // 플레이어나 타일 위에 보이도록 셋팅
        indicatorVisual.transform.localScale = new Vector3(1f, 1f, 1f);

        SerializedObject indSo = new SerializedObject(indicator);
        indSo.FindProperty("targetTilemap").objectReferenceValue = groundTilemap;
        indSo.ApplyModifiedProperties();

        // 6. FarmingManager 매니저 생성 및 연결
        GameObject farmingMgrObj = new GameObject("FarmingManager");
        FarmingManager farmingMgr = farmingMgrObj.AddComponent<FarmingManager>();
        
        SerializedObject so = new SerializedObject(farmingMgr);
        so.FindProperty("groundTilemap").objectReferenceValue = groundTilemap;
        so.FindProperty("cropTilemap").objectReferenceValue = cropTilemap;
        so.FindProperty("tilledDirtTile").objectReferenceValue = dirtTile;
        
        // GrassTile만 tillableTiles에 추가
        SerializedProperty tillableProp = so.FindProperty("tillableTiles");
        tillableProp.arraySize = 1;
        tillableProp.GetArrayElementAtIndex(0).objectReferenceValue = grassTile;
        
        so.FindProperty("cropSprite").objectReferenceValue = GetOrCreateCircleSprite();

        so.ApplyModifiedProperties();

        Debug.Log("2D Tilemap 기반 격자형 바닥 페인팅(길 포함) 및 인디케이터 생성 완료.");

        return indicator;
    }

    private static Tile GetOrCreateTile(string tileName, Color color)
    {
        string folderPath = "Assets/ScriptableObjects/Tiles";
        EnsureFolderExists(folderPath);

        string tilePath = $"{folderPath}/{tileName}.asset";
        Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);

        bool isNew = false;
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            isNew = true;
        }

        // 이미 에셋이 존재하더라도 색상과 스프라이트를 강제로 덮어씌움 (꼬임 방지)
        tile.sprite = GetOrCreateSquareSprite();
        tile.color = color;

        if (isNew)
        {
            AssetDatabase.CreateAsset(tile, tilePath);
        }
        else
        {
            EditorUtility.SetDirty(tile);
        }
        
        AssetDatabase.SaveAssets();

        return tile;
    }

    /// <summary>
    /// 하위 폴더까지 포함해 경로에 해당하는 폴더가 없으면 생성합니다.
    /// </summary>
    private static void EnsureFolderExists(string path)
    {
        if (!AssetDatabase.IsValidFolder(path))
        {
            string[] parts = path.Split('/');
            string currentPath = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string parent = currentPath;
                currentPath = currentPath + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(currentPath))
                {
                    AssetDatabase.CreateFolder(parent, parts[i]);
                }
            }
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  플레이어 생성
    // ═══════════════════════════════════════════════════════════

    private const string PlayerIdleSpritePath = PlayerAnimationSetupTool.IdleSpritePath; // _Pose_Racoon_idle.png

    /// <summary>
    /// 픽셀아트 PNG를 Sprite(Point 필터, 무압축)로 임포트 설정한 뒤 로드합니다. 파일이 없으면 null.
    /// </summary>
    internal static Sprite LoadPixelSprite(string path, int pixelsPerUnit, bool pivotBottom = false)
    {
        if (!System.IO.File.Exists(path)) return null;

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            if (pivotBottom)
            {
                // 피벗을 발바닥(Bottom Center)으로: 탑뷰 Y정렬/발밑 충돌 기준
                TextureImporterSettings texSettings = new TextureImporterSettings();
                importer.ReadTextureSettings(texSettings);
                texSettings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
                importer.SetTextureSettings(texSettings);
                importer.spritePivot = new Vector2(0.5f, 0f);
            }

            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static GameObject CreatePlayer(int interactableLayer, TileIndicator indicator)
    {
        GameObject player = CreateQuadSprite("Player");
        player.tag = "Player";
        player.transform.position = Vector3.zero;

        SpriteRenderer sr = player.GetComponent<SpriteRenderer>();
        sr.sortingOrder = 5;
        // Y정렬 기준점을 스프라이트 중앙이 아니라 피벗(발바닥)으로: 차량 등과 앞뒤를 발 위치로 비교한다.
        sr.spriteSortPoint = SpriteSortPoint.Pivot;

        // 대기(Idle) 스프라이트가 있으면 적용, 없으면 기존 파란 사각형 유지
        Sprite idleSprite = LoadPixelSprite(PlayerIdleSpritePath, 16, pivotBottom: true); // 16 PPU: 32px 캔버스 = 2유닛, 피벗=발바닥
        if (idleSprite != null)
        {
            sr.sprite = idleSprite;
            sr.color = Color.white;
        }
        else
        {
            sr.color = new Color(0.2f, 0.4f, 1f); // 파란색
        }

        // 걷기 애니메이션: 시트가 있으면 슬라이스/클립/컨트롤러를 만들고 Animator를 연결한다.
        // (이동 값은 PlayerController가 Animator 파라미터 MoveX/MoveY/IsMoving으로 전달)
        if (PlayerAnimationSetupTool.EnsurePlayerAnimation(out RuntimeAnimatorController animController, out Sprite walkFirstFrame))
        {
            sr.sprite = walkFirstFrame;
            sr.color = Color.white;
            Animator animator = player.AddComponent<Animator>();
            animator.runtimeAnimatorController = animController;
        }

        // Rigidbody2D
        Rigidbody2D rb = player.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        // Collider: 캐릭터 전체가 아니라 발밑 1칸만 충돌 (머리/어깨가 벽에 걸리지 않게).
        // PlayerFootCollider가 BoxCollider2D를 추가하고 크기/오프셋과 Rigidbody2D 설정을 맞춘다.
        // 스프라이트는 위에서 이미 지정했으므로 그 피벗/PPU를 기준으로 계산된다.
        player.AddComponent<PlayerFootCollider>();

        // Y정렬 (선택): 컴포넌트는 붙여 두되 기본은 Custom Axis 방식이라 꺼져 있다
        player.AddComponent<YSortSprite>();

        // PlayerController (RequireComponent가 Rigidbody2D를 요구하므로 이미 부착됨)
        player.AddComponent<PlayerController>();

        // PlayerInteraction — private SerializeField이므로 SerializedObject로 설정
        PlayerInteraction interaction = player.AddComponent<PlayerInteraction>();
        SerializedObject so = new SerializedObject(interaction);
        so.FindProperty("interactLayer").intValue = 1 << interactableLayer;
        so.FindProperty("tileIndicator").objectReferenceValue = indicator;
        so.ApplyModifiedProperties();

        // 차량 탈취/운전 (E로 탑승·하차)
        player.AddComponent<PlayerCarDriver>();

        return player;
    }

    // ═══════════════════════════════════════════════════════════
    //  카메라 셋업
    // ═══════════════════════════════════════════════════════════

    private static void SetupMainCamera(GameObject player)
    {
        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            GameObject camObj = GameObject.Find("Main Camera");
            if (camObj == null)
            {
                camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
            }
            else
            {
                mainCam = camObj.GetComponent<Camera>();
            }
        }

        // 카메라 생성 및 줌 설정 (숫자가 커질수록 더 멀리서 넓게 보임)
        mainCam.orthographic = true;
        mainCam.orthographicSize = 12f; // 유저 요청: 좀 더 멀리서 바라보도록 기존 9에서 12로 증가

        // 탑뷰 Y정렬: 같은 Sorting Order의 스프라이트끼리 피벗 Y가 낮을수록 앞에 그린다
        mainCam.transparencySortMode = TransparencySortMode.CustomAxis;
        mainCam.transparencySortAxis = new Vector3(0f, 1f, 0f);

        // ── Map_Bounds 생성 (카메라 맵 이동 제한용) ──
        GameObject boundsObj = new GameObject("Map_Bounds");
        // 타일맵과 동일한 부모/레벨에 배치해도 되지만, 관리상 씬 루트에 배치
        BoxCollider2D boxCol = boundsObj.AddComponent<BoxCollider2D>();
        boxCol.isTrigger = true;
        boxCol.size = new Vector2(80f, 80f); // 맵 바닥(Tilemap)과 동일한 크기 설정
        boundsObj.transform.position = Vector3.zero;

        // 기존 CameraFollow 가 있다면 제거
        CameraFollow oldFollow = mainCam.GetComponent<CameraFollow>();
        if (oldFollow != null)
        {
            Object.DestroyImmediate(oldFollow);
        }

        // 카메라 추적 컴포넌트 추가 (새로운 CameraController)
        CameraController follow = mainCam.GetComponent<CameraController>();
        if (follow == null)
        {
            follow = mainCam.gameObject.AddComponent<CameraController>();
        }
        
        SerializedObject so = new SerializedObject(follow);
        so.FindProperty("target").objectReferenceValue = player.transform;
        so.FindProperty("mapBounds").objectReferenceValue = boxCol;
        so.FindProperty("useMapBounds").boolValue = false; // 유저 요청: 맵 밖으로 벗어나도 되게
        
        // 방향별 데드존 박스 설정
        so.FindProperty("deadZoneLeft").floatValue = 5.0f;
        so.FindProperty("deadZoneRight").floatValue = 5.0f;
        so.FindProperty("deadZoneTop").floatValue = 2.0f; // 유저 요청: 상단 데드존 축소
        so.FindProperty("deadZoneBottom").floatValue = 1.0f; // 유저 요청: 하단 데드존 더 축소
        
        so.FindProperty("smoothTime").floatValue = 0.5f; // 유저 요청: 좀 더 늦게 따라오도록 수치 증가
        so.ApplyModifiedProperties();

        // 초기 위치 스냅 (플레이어 위치로)
        mainCam.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, -10f);
    }

    // ═══════════════════════════════════════════════════════════
    //  InventoryManager 생성
    // ═══════════════════════════════════════════════════════════

    private static void CreateInventoryManager(ItemData wheatItem, ItemData hopItem)
    {
        GameObject manager = new GameObject("InventoryManager");
        manager.AddComponent<InventoryManager>();
        
        // 시작 시 아이템 10개씩 인벤토리에 넣어주는 테스트용 스크립트 부착
        TestInventoryInjector injector = manager.AddComponent<TestInventoryInjector>();
        injector.slot1Item = wheatItem;
        injector.slot1Count = 10;
        injector.slot2Item = hopItem;
        injector.slot2Count = 10;
        injector.extraItems = BrewingExtraStock(); // 양조 테스트용 재료 (포도, 보리)
    }

    // ═══════════════════════════════════════════════════════════
    //  테스트 아이템 SO 생성 / 참조
    // ═══════════════════════════════════════════════════════════

    private static ItemData GetOrCreateWheatAsset()
    {
        string path = WheatAssetPath;
        EnsureFolderExists("Assets/Resources/Items");

        ItemData wheat = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (wheat == null)
        {
            wheat = ScriptableObject.CreateInstance<ItemData>();
            wheat.itemID = "crop_wheat";
            wheat.itemName = "밀";
            AssetDatabase.CreateAsset(wheat, path);
            AssetDatabase.SaveAssets();
        }

        wheat.itemType = ItemType.Crop;
        wheat.maxStack = 99;
        wheat.buyPrice = 10;
        wheat.sellPrice = 25;
        wheat.description = "바람에 흩날리는 금빛 밀입니다. 땅에 다시 심을 수도 있습니다.";
        
        wheat.icon = GetOrCreateCircleSprite(); // 둥근 스프라이트 사용
        wheat.isPlantable = true;
        wheat.resultCrop = wheat; // 씨앗이 자라 밀이 됨
        wheat.growthSpeed = CropGrowthSpeed.Fast;

        EditorUtility.SetDirty(wheat);
        AssetDatabase.SaveAssets();

        return wheat;
    }

    private static ItemData GetOrCreateHopAsset()
    {
        string path = "Assets/Resources/Items/Item_Hop.asset";
        EnsureFolderExists("Assets/Resources/Items");

        ItemData hop = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (hop == null)
        {
            hop = ScriptableObject.CreateInstance<ItemData>();
            hop.itemID = "crop_hop";
            hop.itemName = "홉";
            hop.itemType = ItemType.Crop;
            hop.maxStack = 99;
            hop.buyPrice = 15;
            hop.sellPrice = 40;
            hop.description = "덩굴에서 자라는 연청색 홉입니다.";
            
            // 아주 약간 타원형 연청색 아이콘 생성
            hop.icon = CreateOvalSprite(new Color(0.6f, 0.8f, 1f));

            AssetDatabase.CreateAsset(hop, path);
            AssetDatabase.SaveAssets();
        }

        hop.isPlantable = true;
        hop.resultCrop = hop; // 심으면 그대로 홉
        hop.growthSpeed = CropGrowthSpeed.Normal;
        EditorUtility.SetDirty(hop);
        AssetDatabase.SaveAssets();

        return hop;
    }

    /// <summary>
    /// 연청색의 약간 타원형 스프라이트를 생성하여 Assets 폴더에 저장/로드합니다.
    /// </summary>
    private static Sprite CreateOvalSprite(Color color)
    {
        string path = "Assets/Sprites/Icon_HopOval.png";
        EnsureFolderExists("Assets/Sprites");
        
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;
        
        int width = 64;
        int height = 80; // 세로가 살짝 긴 타원형
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        
        Vector2 center = new Vector2(width / 2f, height / 2f);
        float radiusX = width / 2f - 2f;
        float radiusY = height / 2f - 2f;
        
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // 타원 방정식: (x - cx)^2 / rx^2 + (y - cy)^2 / ry^2 <= 1
                float dx = (x - center.x) / radiusX;
                float dy = (y - center.y) / radiusY;
                
                if (dx * dx + dy * dy <= 1f)
                {
                    tex.SetPixel(x, y, color);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }
        tex.Apply();
        
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.Refresh();
        
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 64f;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
        }
        
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ═══════════════════════════════════════════════════════════
    //  수확 노드 생성
    // ═══════════════════════════════════════════════════════════

    private static void CreateHarvestWheat(ItemData wheatItem, int interactableLayer)
    {
        GameObject harvest = CreateCircleSprite("Harvest_Wheat");
        harvest.transform.position = new Vector3(2f, 0f, 0f);
        harvest.layer = interactableLayer;

        SpriteRenderer sr = harvest.GetComponent<SpriteRenderer>();
        sr.color = new Color(1f, 0.85f, 0.2f); // 노란색
        sr.sortingOrder = 1;

        // CircleCollider2D (Trigger)
        CircleCollider2D col = harvest.GetComponent<CircleCollider2D>();
        if (col == null) col = harvest.AddComponent<CircleCollider2D>();
        col.isTrigger = true;

        // HarvestNode — private SerializeField이므로 SerializedObject로 설정
        HarvestNode node = harvest.AddComponent<HarvestNode>();
        SerializedObject so = new SerializedObject(node);
        so.FindProperty("harvestItem").objectReferenceValue = wheatItem;
        so.FindProperty("seedItem").objectReferenceValue = null; // 이제 별도 씨앗이 없으므로 null
        so.FindProperty("seedDropChance").floatValue = 0f;
        so.FindProperty("harvestAmount").intValue = 1;
        so.FindProperty("destroyOnHarvest").boolValue = true;
        so.FindProperty("respawnTime").floatValue = 3f;
        so.FindProperty("spriteRenderer").objectReferenceValue = sr;
        so.ApplyModifiedProperties();
    }

    // ═══════════════════════════════════════════════════════════
    //  Time Manager 생성
    // ═══════════════════════════════════════════════════════════
    
    private static void CreateTimeManager()
    {
        GameObject managersObj = GameObject.Find("Managers");
        if (managersObj == null)
        {
            managersObj = new GameObject("Managers");
        }

        TimeManager tm = managersObj.GetComponent<TimeManager>();
        if (tm == null)
        {
            tm = managersObj.AddComponent<TimeManager>();
        }
        
        SerializedObject so = new SerializedObject(tm);
        so.FindProperty("realSecondsPerGameMinute").floatValue = 1.0f; // 현실 1초 = 1분
        so.ApplyModifiedProperties();
    }
    // ═══════════════════════════════════════════════════════════
    //  HUD Canvas 생성
    // ═══════════════════════════════════════════════════════════

    private static void CreateHUDCanvas()
    {
        // ── EventSystem (없으면 생성) ───────────────────────────
        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        // ── Canvas ──────────────────────────────────────────────
        GameObject canvasObj = new GameObject("HUD_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // ── 반투명 배경 패널 ────────────────────────────────────
        GameObject bgObj = new GameObject("PromptBackground");
        bgObj.transform.SetParent(canvasObj.transform, false);

        // Image를 먼저 추가해야 RectTransform이 자동 생성됨
        Image bgImage = bgObj.AddComponent<Image>();
        bgImage.color = new Color(0f, 0f, 0f, 0.6f);

        RectTransform bgRt = bgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = new Vector2(0.5f, 0f);
        bgRt.anchorMax = new Vector2(0.5f, 0f);
        bgRt.pivot = new Vector2(0.5f, 0f);
        bgRt.anchoredPosition = new Vector2(0f, 250f); // 퀵바와 아이템 이름 위로 올라오도록 250f로 수정
        // sizeDelta 수동 설정 제거 (자동 크기 조절)

        // 패널 자동 크기 조절: HorizontalLayoutGroup 추가
        HorizontalLayoutGroup promptHlg = bgObj.AddComponent<HorizontalLayoutGroup>();
        promptHlg.padding = new RectOffset(20, 20, 10, 10);
        promptHlg.childAlignment = TextAnchor.MiddleCenter;
        promptHlg.childControlWidth = true;
        promptHlg.childControlHeight = true;
        promptHlg.childForceExpandWidth = false;
        promptHlg.childForceExpandHeight = false;

        // 패널 ContentSizeFitter 추가
        ContentSizeFitter bgCsf = bgObj.AddComponent<ContentSizeFitter>();
        bgCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        bgCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // ── 프롬프트 Text ───────────────────────────────────────
        GameObject textObj = new GameObject("PromptText");
        textObj.transform.SetParent(bgObj.transform, false);

        // Text를 먼저 추가해야 RectTransform이 자동 생성됨
        TMPro.TextMeshProUGUI text = textObj.AddComponent<TMPro.TextMeshProUGUI>();

        RectTransform rt = textObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        text.text = "";
        text.fontSize = 56; text.characterSpacing = 5f; text.lineSpacing = 15f; // 폰트 사이즈
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = Color.white;
        text.textWrappingMode = TMPro.TextWrappingModes.NoWrap; // text.overflowMode = TMPro.TextOverflowModes.Overflow; // 강제 줄바꿈 방지
        text.overflowMode = TMPro.TextOverflowModes.Overflow;
        text.raycastTarget = false;

        // 텍스트 ContentSizeFitter 추가
        ContentSizeFitter textCsf = textObj.AddComponent<ContentSizeFitter>();
        textCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        textCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 폰트 로드
        TMPro.TMP_FontAsset loadedFont = LoadFont();
        text.font = loadedFont;

        // Outline
        Outline outline = textObj.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(3f, -3f);

        // 초기 상태: 배경+텍스트 함께 비활성화
        bgObj.SetActive(false);

        // ── InteractionHUD 컴포넌트 부착 + promptText 연결 ──────
        InteractionHUD hud = canvasObj.AddComponent<InteractionHUD>();
        SerializedObject so = new SerializedObject(hud);
        so.FindProperty("promptText").objectReferenceValue = text;
        so.ApplyModifiedProperties();

        // ── 플로팅 툴팁 (FloatingTooltip) 생성 ──────────────────────
        GameObject ftObj = new GameObject("FloatingTooltip_Panel");
        ftObj.transform.SetParent(canvasObj.transform, false);

        Image ftImage = ftObj.AddComponent<Image>();
        ftImage.color = new Color(0f, 0f, 0f, 0.7f);

        RectTransform ftRt = ftObj.GetComponent<RectTransform>();
        ftRt.anchorMin = new Vector2(0f, 0f); // ScreenSpaceOverlay 위치 계산 편의
        ftRt.anchorMax = new Vector2(0f, 0f);
        ftRt.pivot = new Vector2(0.5f, 0.5f);
        
        HorizontalLayoutGroup ftHlg = ftObj.AddComponent<HorizontalLayoutGroup>();
        ftHlg.padding = new RectOffset(20, 20, 10, 10);
        ftHlg.childAlignment = TextAnchor.MiddleCenter;
        ftHlg.childControlWidth = true;
        ftHlg.childControlHeight = true;
        ftHlg.childForceExpandWidth = false;
        ftHlg.childForceExpandHeight = false;

        ContentSizeFitter ftCsf = ftObj.AddComponent<ContentSizeFitter>();
        ftCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        ftCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject ftTextObj = new GameObject("TooltipText");
        ftTextObj.transform.SetParent(ftObj.transform, false);

        TMPro.TextMeshProUGUI ftText = ftTextObj.AddComponent<TMPro.TextMeshProUGUI>();
        ftText.text = "";
        ftText.font = loadedFont;
        ftText.fontSize = 56; ftText.characterSpacing = 5f; ftText.lineSpacing = 15f; 
        ftText.alignment = TMPro.TextAlignmentOptions.Center;
        ftText.color = Color.white;
        ftText.textWrappingMode = TMPro.TextWrappingModes.NoWrap; // text.overflowMode = TMPro.TextOverflowModes.Overflow;
        ftText.overflowMode = TMPro.TextOverflowModes.Overflow;
        ftText.raycastTarget = false;

        ContentSizeFitter ftTextCsf = ftTextObj.AddComponent<ContentSizeFitter>();
        ftTextCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        ftTextCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        
        Outline ftOutline = ftTextObj.AddComponent<Outline>();
        ftOutline.effectColor = Color.black;
        ftOutline.effectDistance = new Vector2(2f, -2f);

        FloatingTooltip ftComp = ftObj.AddComponent<FloatingTooltip>();
        SerializedObject ftSo = new SerializedObject(ftComp);
        ftSo.FindProperty("rectTransform").objectReferenceValue = ftRt;
        ftSo.FindProperty("tooltipText").objectReferenceValue = ftText;
        ftSo.ApplyModifiedProperties();
        // 비활성화는 FloatingTooltip.Start()에서 처리됨 (Awake → Instance 설정 보장)

        // ═══════════════════════════════════════════════════════════
        //  Quickbar UI 생성
        // ═══════════════════════════════════════════════════════════
        
        // 1. Quickbar_Panel 생성
        GameObject qbObj = new GameObject("Quickbar_Panel");
        qbObj.transform.SetParent(canvasObj.transform, false);

        RectTransform qbRt = qbObj.AddComponent<RectTransform>();
        qbRt.anchorMin = new Vector2(0.5f, 0f);
        qbRt.anchorMax = new Vector2(0.5f, 0f);
        qbRt.pivot = new Vector2(0.5f, 0f);
        qbRt.anchoredPosition = new Vector2(0f, 20f); // 바닥에서 조금 띄움
        qbRt.sizeDelta = new Vector2(1200f, 160f); // 10칸이 여유있게 들어갈 크기

        Image qbBg = qbObj.AddComponent<Image>();
        qbBg.color = new Color(0.3f, 0.3f, 0.3f, 1f); // 밝고 완전 불투명한 배경

        UnityEngine.UI.HorizontalLayoutGroup hlg = qbObj.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.padding = new RectOffset(30, 30, 30, 30); // 상하좌우 여유롭게
        hlg.spacing = 15f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        InventoryUI invUI = qbObj.AddComponent<InventoryUI>();
        SerializedObject invSo = new SerializedObject(invUI);
        SerializedProperty slotsProp = invSo.FindProperty("slots");
        slotsProp.arraySize = 10; // 슬롯 10개로 확장

        // 2. 슬롯 10개 생성
        for (int i = 0; i < 10; i++)
        {
            // Slot 배경
            GameObject slotObj = new GameObject($"Slot_{i}");
            slotObj.transform.SetParent(qbObj.transform, false);
            
            Image slotBg = slotObj.AddComponent<Image>();
            slotBg.color = new Color(0f, 0f, 0f, 0.5f);
            
            RectTransform slotRt = slotObj.GetComponent<RectTransform>();
            slotRt.sizeDelta = new Vector2(100f, 100f); // 크기 확대

            // Highlight (선택된 슬롯을 감싸는 회색 테두리 사각형)
            GameObject hlObj = new GameObject("Highlight");
            hlObj.transform.SetParent(slotObj.transform, false);
            Image hlImg = hlObj.AddComponent<Image>();
            hlImg.sprite = GetOrCreateSquareSprite(); // 기본 네모
            hlImg.color = new Color(0.7f, 0.7f, 0.7f, 0.5f); // 약간 투명한 회색 배경
            
            Outline hlOutline = hlObj.AddComponent<Outline>();
            hlOutline.effectColor = new Color(0.8f, 0.8f, 0.8f, 1f); // 뚜렷한 회색 테두리
            hlOutline.effectDistance = new Vector2(3f, -3f);
            
            hlImg.enabled = false; // 초기엔 꺼둠 (선택 시 켜짐)

            RectTransform hlRt = hlObj.GetComponent<RectTransform>();
            hlRt.anchorMin = Vector2.zero;
            hlRt.anchorMax = Vector2.one;
            hlRt.offsetMin = new Vector2(-4f, -4f); // 슬롯보다 살짝 밖으로
            hlRt.offsetMax = new Vector2(4f, 4f);

            // Icon 이미지
            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(slotObj.transform, false);
            
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = GetOrCreateSquareSprite(); // 스프라이트가 없을 때 대비
            iconImg.enabled = false;
            
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(10f, 10f); // 패딩
            iconRt.offsetMax = new Vector2(-10f, -10f);

            // CountText (수량 표시)
            GameObject countObj = new GameObject("CountText");
            countObj.transform.SetParent(slotObj.transform, false);
            
            TMPro.TextMeshProUGUI countTxt = countObj.AddComponent<TMPro.TextMeshProUGUI>();
            countTxt.text = "";
            countTxt.fontSize = 32; countTxt.characterSpacing = 3f;
            countTxt.alignment = TMPro.TextAlignmentOptions.BottomRight;
            countTxt.color = Color.white;
            countTxt.font = loadedFont;

            Outline countOutline = countObj.AddComponent<Outline>();
            countOutline.effectColor = Color.black;
            countOutline.effectDistance = new Vector2(2f, -2f);
            
            RectTransform countRt = countObj.GetComponent<RectTransform>();
            countRt.anchorMin = new Vector2(1f, 0f); // 우측 하단 앵커
            countRt.anchorMax = new Vector2(1f, 0f);
            countRt.pivot = new Vector2(1f, 0f);
            countRt.anchoredPosition = new Vector2(-5f, 5f);
            countRt.sizeDelta = new Vector2(60f, 50f);

            // SlotUI 부착 및 할당
            SlotUI slotUI = slotObj.AddComponent<SlotUI>();
            slotUI.slotIndex = i; // 퀵바 인덱스 직접 부여 (매우 중요)
            
            SerializedObject slotSo = new SerializedObject(slotUI);
            slotSo.FindProperty("iconImage").objectReferenceValue = iconImg;
            slotSo.FindProperty("countText").objectReferenceValue = countTxt;
            slotSo.FindProperty("highlightImage").objectReferenceValue = hlImg; // 하이라이트 할당!
            
            SerializedProperty slotTypeProp = slotSo.FindProperty("slotType");
            if (slotTypeProp != null) slotTypeProp.enumValueIndex = 1; // 1 = SlotType.Quickbar
            
            slotSo.ApplyModifiedProperties();

            // InventoryUI 배열에 추가
            slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotUI;
        }

        // ── 선택된 아이템 이름 텍스트 생성 (퀵바 상단) ──
        GameObject selectedItemNameObj = new GameObject("SelectedItemNameText");
        selectedItemNameObj.transform.SetParent(canvasObj.transform, false);
        
        TMPro.TextMeshProUGUI selectedItemNameTxt = selectedItemNameObj.AddComponent<TMPro.TextMeshProUGUI>();
        selectedItemNameTxt.text = "";
        selectedItemNameTxt.font = loadedFont;
        selectedItemNameTxt.fontSize = 48; selectedItemNameTxt.characterSpacing = 5f;
        selectedItemNameTxt.alignment = TMPro.TextAlignmentOptions.Center;
        selectedItemNameTxt.color = Color.white;
        selectedItemNameTxt.raycastTarget = false;
        
        Outline nameOutline = selectedItemNameObj.AddComponent<Outline>();
        nameOutline.effectColor = Color.black;
        nameOutline.effectDistance = new Vector2(2f, -2f);

        RectTransform nameRt = selectedItemNameObj.GetComponent<RectTransform>();
        nameRt.anchorMin = new Vector2(0.5f, 0f);
        nameRt.anchorMax = new Vector2(0.5f, 0f);
        nameRt.pivot = new Vector2(0.5f, 0f);
        nameRt.anchoredPosition = new Vector2(0f, 190f); // 퀵바(160) 바로 위
        nameRt.sizeDelta = new Vector2(600f, 80f);
        
        invSo.FindProperty("selectedItemNameText").objectReferenceValue = selectedItemNameTxt;
        invSo.ApplyModifiedProperties();

        // ═══════════════════════════════════════════════════════════
        //  Full Inventory UI 생성
        // ═══════════════════════════════════════════════════════════
        GameObject fullInvObj = new GameObject("FullInventory_Panel");
        fullInvObj.transform.SetParent(canvasObj.transform, false);

        RectTransform fullInvRt = fullInvObj.AddComponent<RectTransform>();
        fullInvRt.anchorMin = new Vector2(0.5f, 0.5f);
        fullInvRt.anchorMax = new Vector2(0.5f, 0.5f);
        fullInvRt.pivot = new Vector2(0.5f, 0.5f);
        fullInvRt.anchoredPosition = Vector2.zero;
        fullInvRt.sizeDelta = new Vector2(750f, 750f); // 크기 1.5배 확대

        Image fullInvBg = fullInvObj.AddComponent<Image>();
        fullInvBg.color = new Color(0.35f, 0.35f, 0.35f, 1f); // 밝은 회색, 완전 불투명

        GridLayoutGroup grid = fullInvObj.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(110f, 110f); // 슬롯 크기 확대
        grid.spacing = new Vector2(20f, 20f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        grid.padding = new RectOffset(40, 40, 40, 40);
        grid.childAlignment = TextAnchor.MiddleCenter;

        FullInventoryUI fullUI = canvasObj.AddComponent<FullInventoryUI>();
        fullUI.inventoryPanel = fullInvObj;
        
        SerializedObject fullUI_So = new SerializedObject(fullUI);
        SerializedProperty allSlotsProp = fullUI_So.FindProperty("allSlots");
        allSlotsProp.arraySize = 25;

        // 25개 슬롯 자동 생성
        for (int i = 0; i < 25; i++)
        {
            GameObject slotObj = new GameObject($"Slot_{i}");
            slotObj.transform.SetParent(fullInvObj.transform, false);
            
            Image slotBg = slotObj.AddComponent<Image>();
            slotBg.color = new Color(0f, 0f, 0f, 0.5f);

            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(slotObj.transform, false);
            
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = GetOrCreateSquareSprite();
            iconImg.enabled = false;
            
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(8f, 8f);
            iconRt.offsetMax = new Vector2(-8f, -8f);

            GameObject countObj = new GameObject("CountText");
            countObj.transform.SetParent(slotObj.transform, false);
            
            TMPro.TextMeshProUGUI countTxt = countObj.AddComponent<TMPro.TextMeshProUGUI>();
            countTxt.text = "";
            countTxt.fontSize = 32; countTxt.characterSpacing = 3f;
            countTxt.alignment = TMPro.TextAlignmentOptions.BottomRight;
            countTxt.color = Color.white;
            countTxt.font = loadedFont;
            countTxt.raycastTarget = false; // 마우스 클릭 방해 방지

            Outline countOutline = countObj.AddComponent<Outline>();
            countOutline.effectColor = Color.black;
            countOutline.effectDistance = new Vector2(2f, -2f);
            
            RectTransform countRt = countObj.GetComponent<RectTransform>();
            countRt.anchorMin = new Vector2(1f, 0f);
            countRt.anchorMax = new Vector2(1f, 0f);
            countRt.pivot = new Vector2(1f, 0f);
            countRt.anchoredPosition = new Vector2(-2f, 2f);
            countRt.sizeDelta = new Vector2(60f, 50f);

            SlotUI slotUI = slotObj.AddComponent<SlotUI>();
            slotUI.slotIndex = i; // 인덱스 직접 부여
            SerializedObject slotSo = new SerializedObject(slotUI);
            slotSo.FindProperty("iconImage").objectReferenceValue = iconImg;
            slotSo.FindProperty("countText").objectReferenceValue = countTxt;
            slotSo.ApplyModifiedProperties();

            allSlotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotUI;
        }

        // Hover Outline (Cursor) 생성 
        GameObject hoverObj = new GameObject("HoverOutline");
        // 커서를 Grid 바깥으로 빼기보다는 FullInventoryUI에서 직접 동적으로 부모를 바꿀 예정이므로 패널 아래 둡니다.
        hoverObj.transform.SetParent(fullInvObj.transform, false);
        
        LayoutElement le1 = hoverObj.AddComponent<LayoutElement>();
        le1.ignoreLayout = true;
        
        Image hoverImg = hoverObj.AddComponent<Image>();
        hoverImg.sprite = GetOrCreateHollowSquareSprite();
        hoverImg.color = Color.white; // 불투명한 흰색
        hoverImg.raycastTarget = false;
        
        RectTransform hoverRt = hoverObj.GetComponent<RectTransform>();
        hoverRt.anchorMin = new Vector2(0.5f, 0.5f);
        hoverRt.anchorMax = new Vector2(0.5f, 0.5f);
        hoverRt.sizeDelta = new Vector2(122f, 122f); // 슬롯 110f 보다 약간 큼
        
        fullUI_So.FindProperty("hoverOutlineRect").objectReferenceValue = hoverRt;

        fullUI_So.ApplyModifiedProperties();

        fullInvObj.SetActive(false);
        
        // ── Time UI 패널 생성 (우측 상단) ───────────────────────────
        GameObject timePanelObj = new GameObject("Time_Panel");
        timePanelObj.transform.SetParent(canvasObj.transform, false);
        
        Image timeBg = timePanelObj.AddComponent<Image>();
        timeBg.color = new Color(0f, 0f, 0f, 0.95f); // 반투명 검은색 배경
        
        RectTransform timeRt = timePanelObj.GetComponent<RectTransform>();
        timeRt.anchorMin = new Vector2(1f, 1f);
        timeRt.anchorMax = new Vector2(1f, 1f);
        timeRt.pivot = new Vector2(1f, 1f);
        timeRt.anchoredPosition = new Vector2(-20f, -20f); // 우측 상단 여백
        timeRt.sizeDelta = new Vector2(500f, 150f); // 적당히 긴 사이즈

        GameObject timeTextObj = new GameObject("TimeText");
        timeTextObj.transform.SetParent(timePanelObj.transform, false);
        
        TMPro.TextMeshProUGUI timeTxt = timeTextObj.AddComponent<TMPro.TextMeshProUGUI>();
        timeTxt.font = loadedFont;
        timeTxt.fontSize = 48; timeTxt.characterSpacing = 5f;
        timeTxt.color = Color.white;
        timeTxt.alignment = TMPro.TextAlignmentOptions.Center;
        
        RectTransform timeTxtRt = timeTextObj.GetComponent<RectTransform>();
        timeTxtRt.anchorMin = Vector2.zero;
        timeTxtRt.anchorMax = Vector2.one;
        timeTxtRt.offsetMin = Vector2.zero;
        timeTxtRt.offsetMax = Vector2.zero;
        
        // TimeUI 스크립트 부착
        timeTextObj.AddComponent<TimeUI>();

        // 일시정지 및 설정 메뉴 생성
        SetupPauseMenu(canvasObj.transform, loadedFont);

        // ─── 키 도우미 패널 생성 ───────────────────────────────
        GameObject keyHelpPanel = new GameObject("KeyHelp_Panel", typeof(RectTransform));
        keyHelpPanel.transform.SetParent(canvasObj.transform, false);

        RectTransform khRt = keyHelpPanel.GetComponent<RectTransform>();
        khRt.anchorMin = new Vector2(0, 0.75f); // 상단과 중앙 사이의 1/4 지점
        khRt.anchorMax = new Vector2(0, 0.75f);
        khRt.pivot     = new Vector2(0, 0.5f);
        khRt.anchoredPosition = new Vector2(20, 0); // 화면 좌측
        khRt.sizeDelta = new Vector2(400, 0); // 넓이 키움, 높이는 자동

        Image khBg = keyHelpPanel.AddComponent<Image>();
        khBg.color = new Color(0, 0, 0, 0.55f);

        VerticalLayoutGroup khVlg = keyHelpPanel.AddComponent<VerticalLayoutGroup>();
        khVlg.padding = new RectOffset(18, 18, 14, 14);
        khVlg.spacing = 8;
        khVlg.childControlWidth  = true;
        khVlg.childControlHeight = true;
        khVlg.childForceExpandWidth  = true;
        khVlg.childForceExpandHeight = false;

        ContentSizeFitter khCsf = keyHelpPanel.AddComponent<ContentSizeFitter>();
        khCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 헬퍼: 텍스트 줄 추가 + LocalizedText 부착
        System.Action<string, string, int, bool> addLine = (defaultTxt, locKey, size, bold) =>
        {
            GameObject lineObj = new GameObject("Line_" + locKey, typeof(RectTransform));
            lineObj.transform.SetParent(keyHelpPanel.transform, false);
            TMPro.TextMeshProUGUI tmp = lineObj.AddComponent<TMPro.TextMeshProUGUI>();
            tmp.text      = defaultTxt;
            tmp.font      = loadedFont;
            tmp.fontSize  = size;
            tmp.color     = Color.white;
            tmp.fontStyle = bold ? TMPro.FontStyles.Bold : TMPro.FontStyles.Normal;
            tmp.alignment = TMPro.TextAlignmentOptions.Left;
            // LocalizedText 부착
            LocalizedText lt = lineObj.AddComponent<LocalizedText>();
            lt.textKey = locKey;
        };

        addLine("--- 조작 가이드 ---",           "guide_title",            28, true);
        addLine("WASD / 방향키 : 이동",          "guide_move",             26, false);
        addLine("ESC : 일시정지 / 닫기",         "guide_pause",            26, false);
        addLine("Shift : 달리기",                "guide_run",              26, false);
        addLine("우클릭 / Space : 괭이질 (땅 갈기)", "guide_hoe",              26, false);
        addLine("1 ~ 0 (1~10) : 퀵슬롯 직접 지정", "guide_quickslot_num",    26, false);
        addLine("마우스 스크롤 : 퀵슬롯 선택",   "guide_quickslot_scroll", 26, false);
        // [Fix #8] 실제 조작(F=심기, Tab 미매핑)에 맞춰 안내 패널 문구도 갱신.
        // LocalizationManager의 guide_interact/guide_inventory 수정과 guide_plant
        // 신설과 짝을 맞춘 것 - 여기서만 고치면 LocalizedText가 다시 원래 하드코딩된
        // defaultTxt로 보이는 문제는 없지만(런타임에 LocalizationManager가 즉시
        // 덮어씀), 에디터에서 텍스트를 미리 볼 때 혼동을 피하기 위해 default 문구도
        // 함께 맞춰둔다.
        addLine("좌클릭 / E : 상호작용 (문 열기/수확)", "guide_interact",         26, false);
        addLine("F : 심기",                 "guide_plant",            26, false);
        addLine("I : 인벤토리",                  "guide_inventory",        26, false);
        addLine("F1 : 도움말 켜기/끄기",         "guide_help",             26, false);

        // KeyHelpPanel 컴포넌트 부착 (GameManagers에)
        GameObject gameManagers = GameObject.Find("GameManagers");
        if (gameManagers == null)
            gameManagers = new GameObject("GameManagers");

        System.Type khType = System.Type.GetType("KeyHelpPanel");
        if (khType == null)
        {
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                khType = asm.GetType("KeyHelpPanel");
                if (khType != null) break;
            }
        }
        if (khType != null)
        {
            Component khComp = gameManagers.GetComponent(khType) ?? gameManagers.AddComponent(khType);
            SerializedObject khSo = new SerializedObject(khComp);
            khSo.FindProperty("helpPanel").objectReferenceValue = keyHelpPanel;
            khSo.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            Debug.LogWarning("[TestSceneSetupTool] KeyHelpPanel 타입을 찾지 못했습니다. 유니티 컴파일 후 다시 실행해주세요.");
        }
        // ────────────────────────────────────────────────────────

        Debug.Log($"HUD Canvas 생성 완료. 폰트: {(loadedFont != null ? loadedFont.name : "없음 — 폰트 수동 할당 필요")}");
    }

    private static void SetupPauseMenu(Transform parent, TMPro.TMP_FontAsset font)
    {
        GameObject gm = GameObject.Find("GameManagers");
        if (gm == null) gm = new GameObject("GameManagers");

        // [Fix] PauseManager를 예전에는 "GameManagers"에 붙였는데, 그 오브젝트에는
        // InventoryManager/TimeManager처럼 DontDestroyOnLoad로 진짜 씬을 넘어 살아야
        // 하는 매니저들도 같이 붙어있음. DontDestroyOnLoad는 "오브젝트 전체"(그 위의
        // 모든 컴포넌트)를 살리는 것이라서, PauseManager 스크립트 자체에서
        // DontDestroyOnLoad 호출을 뺀 것과 무관하게 GameManagers는 여전히 살아남음.
        // 그 결과 씬을 다시 로드하면: 새로 생기는 GameManagers의 PauseManager.Awake()가
        // "Instance != null"(1차 세션의 것이 아직 살아있음)을 보고
        // Destroy(gameObject); return;으로 Instance를 갱신하지도 못한 채 빠져버려서,
        // PauseManager.Instance가 영원히 "1차 세션의, pausePanel 등이 이미 파괴된"
        // 낡은 인스턴스를 가리키게 됨. ESC를 누르면 Time.timeScale=0f는 무조건
        // 실행되지만 pausePanel은 null 체크에 걸려 조용히 무시되어(SetActive 호출
        // 자체가 안 됨, 에러도 안 남) 일시정지 메뉴가 전혀 안 뜨고 풀리지도 않는
        // 문제로 이어짐(사용자 재현: "이어하기/새게임 후 ESC 누르면 화면이 멈추고
        // 키도 안 먹힌다"). PauseManager는 GameManagers와 라이프사이클이 완전히
        // 달라야 하므로(씬 전용 UI 참조를 들고 있어 씬이 바뀔 때마다 새로 만들어져야
        // 함) 별도의 독립 오브젝트로 분리한다.
        GameObject pmObj = GameObject.Find("PauseManager");
        if (pmObj == null) pmObj = new GameObject("PauseManager");

        PauseManager pauseManager = pmObj.GetComponent<PauseManager>();
        if (pauseManager == null) pauseManager = pmObj.AddComponent<PauseManager>();

        SaveManager saveManager = gm.GetComponent<SaveManager>();
        if (saveManager == null) saveManager = gm.AddComponent<SaveManager>();

        LocalizationManager locManager = gm.GetComponent<LocalizationManager>();
        if (locManager == null) locManager = gm.AddComponent<LocalizationManager>();

        // 공통 버튼 생성 헬퍼
        Button CreateBtn(string name, string text, string textKey, Transform parentTransform, float width = 500, float height = 100)
        {
            GameObject btnObj = TMPro.TMP_DefaultControls.CreateButton(new TMPro.TMP_DefaultControls.Resources());
            btnObj.name = name;
            btnObj.transform.SetParent(parentTransform, false);
            btnObj.GetComponent<RectTransform>().sizeDelta = new Vector2(width, height);
            Button btn = btnObj.GetComponent<Button>();
            TMPro.TextMeshProUGUI txt = btnObj.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            txt.text = text;
            txt.font = font;
            txt.fontSize = 40;
            
            if (!string.IsNullOrEmpty(textKey))
            {
                LocalizedText loc = txt.gameObject.AddComponent<LocalizedText>();
                loc.textKey = textKey;
            }
            
            return btn;
        }

        GameObject CreateSettingsRow(string labelStr, string labelKey, Transform parentPanel)
        {
            GameObject row = new GameObject("Row_" + labelKey, typeof(RectTransform));
            row.transform.SetParent(parentPanel, false);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(750, 60); 
            
            HorizontalLayoutGroup rowHlg = row.AddComponent<HorizontalLayoutGroup>();
            rowHlg.childAlignment = TextAnchor.MiddleLeft;
            rowHlg.spacing = 20;
            rowHlg.childControlWidth = false; rowHlg.childControlHeight = false;
            rowHlg.childForceExpandWidth = false; rowHlg.childForceExpandHeight = false;

            GameObject labelObj = new GameObject("Label_" + labelKey, typeof(RectTransform));
            labelObj.transform.SetParent(row.transform, false);
            labelObj.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 60); 
            TMPro.TextMeshProUGUI labelTxt = labelObj.AddComponent<TMPro.TextMeshProUGUI>();
            labelTxt.text = labelStr;
            labelTxt.font = font;
            labelTxt.fontSize = 32;
            labelTxt.color = Color.white;
            labelTxt.alignment = TMPro.TextAlignmentOptions.Left; // 수직 가운데, 수평 왼쪽 정렬
            if (!string.IsNullOrEmpty(labelKey))
            {
                LocalizedText loc = labelObj.AddComponent<LocalizedText>();
                loc.textKey = labelKey;
            }

            return row;
        }

        // 1. Pause Panel
        GameObject pausePanel = new GameObject("PauseMenu_Panel", typeof(RectTransform));
        pausePanel.transform.SetParent(parent, false);
        RectTransform pauseRt = pausePanel.GetComponent<RectTransform>();
        pauseRt.anchorMin = Vector2.zero; pauseRt.anchorMax = Vector2.one;
        pauseRt.offsetMin = Vector2.zero; pauseRt.offsetMax = Vector2.zero;
        Image pauseBg = pausePanel.AddComponent<Image>();
        pauseBg.color = new Color(0, 0, 0, 0.96f); // 배경 불투명도 증가

        VerticalLayoutGroup vlg = pausePanel.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 30; // 간격 넓힘
        vlg.childControlWidth = false; vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false; vlg.childForceExpandHeight = false;

        // Pause Menu Buttons
        Button btnSave = CreateBtn("Button_Save", "저장하기", "ui_save", pausePanel.transform);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnSave.onClick, new UnityEngine.Events.UnityAction(pauseManager.SaveGame));

        Button btnSettings = CreateBtn("Button_Settings", "환경설정", "ui_settings", pausePanel.transform);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnSettings.onClick, new UnityEngine.Events.UnityAction(pauseManager.OpenSettings));

        Button btnMainMenu = CreateBtn("Button_MainMenu", "메인메뉴로 나가기", "ui_mainmenu", pausePanel.transform);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnMainMenu.onClick, new UnityEngine.Events.UnityAction(pauseManager.PromptMainMenu));

        Button btnQuit = CreateBtn("Button_Quit", "게임종료", "ui_quit", pausePanel.transform);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnQuit.onClick, new UnityEngine.Events.UnityAction(pauseManager.PromptQuitGame));

        // Spacer to separate "Continue" button
        GameObject spacer = new GameObject("Spacer", typeof(RectTransform));
        spacer.transform.SetParent(pausePanel.transform, false);
        LayoutElement le = spacer.AddComponent<LayoutElement>();
        le.minHeight = 80;

        Button btnResume = CreateBtn("Button_Resume", "계속하기", "ui_continue", pausePanel.transform);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnResume.onClick, new UnityEngine.Events.UnityAction(pauseManager.ResumeGame));

        // 2. Settings Panel
        GameObject settingsPanel = new GameObject("SettingsMenu_Panel", typeof(RectTransform));
        settingsPanel.transform.SetParent(parent, false);
        RectTransform settingsRt = settingsPanel.GetComponent<RectTransform>();
        settingsRt.anchorMin = Vector2.zero; settingsRt.anchorMax = Vector2.one;
        settingsRt.offsetMin = Vector2.zero; settingsRt.offsetMax = Vector2.zero;
        Image settingsBg = settingsPanel.AddComponent<Image>();
        settingsBg.color = new Color(0, 0, 0, 0.99f); // 배경 불투명도 증가

        VerticalLayoutGroup settingsVlg = settingsPanel.AddComponent<VerticalLayoutGroup>();
        settingsVlg.childAlignment = TextAnchor.MiddleCenter;
        settingsVlg.spacing = 30;
        settingsVlg.childControlWidth = false; settingsVlg.childControlHeight = false;
        settingsVlg.childForceExpandWidth = false; settingsVlg.childForceExpandHeight = false;

        // 1. Resolution
        GameObject rowRes = CreateSettingsRow("해상도 설정", "ui_resolution", settingsPanel.transform);
        GameObject dropResObj = TMPro.TMP_DefaultControls.CreateDropdown(new TMPro.TMP_DefaultControls.Resources());
        dropResObj.name = "Dropdown_Resolution";
        dropResObj.transform.SetParent(rowRes.transform, false);
        dropResObj.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 60);
        TMPro.TMP_Dropdown dropRes = dropResObj.GetComponent<TMPro.TMP_Dropdown>();
        foreach (var t in dropResObj.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) { t.font = font; t.fontSize = 32; }
        if (dropRes.template != null) {
            dropRes.template.sizeDelta = new Vector2(0, 400);
            if (dropRes.template.GetComponent<ScrollRect>() != null) dropRes.template.GetComponent<ScrollRect>().scrollSensitivity = 50f;
            
            Transform resContent = dropRes.template.Find("Viewport/Content");
            if (resContent != null) {
                VerticalLayoutGroup resVlg = resContent.GetComponent<VerticalLayoutGroup>();
                if (resVlg != null) resVlg.padding = new RectOffset(0, 0, 10, 20);
            }

            Toggle itemToggle = dropRes.template.GetComponentInChildren<Toggle>(true);
            if (itemToggle != null) itemToggle.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 70);
        }

        // 2. Language
        GameObject rowLang = CreateSettingsRow("언어 설정", "ui_language", settingsPanel.transform);
        GameObject dropLangObj = TMPro.TMP_DefaultControls.CreateDropdown(new TMPro.TMP_DefaultControls.Resources());
        dropLangObj.name = "Dropdown_Language";
        dropLangObj.transform.SetParent(rowLang.transform, false);
        dropLangObj.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 60);
        TMPro.TMP_Dropdown dropLang = dropLangObj.GetComponent<TMPro.TMP_Dropdown>();
        foreach (var t in dropLangObj.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)) { t.font = font; t.fontSize = 32; }
        if (dropLang.template != null) {
            dropLang.template.sizeDelta = new Vector2(0, 300);
            if (dropLang.template.GetComponent<ScrollRect>() != null) dropLang.template.GetComponent<ScrollRect>().scrollSensitivity = 50f;
            
            Transform langContent = dropLang.template.Find("Viewport/Content");
            if (langContent != null) {
                VerticalLayoutGroup langVlg = langContent.GetComponent<VerticalLayoutGroup>();
                if (langVlg != null) langVlg.padding = new RectOffset(0, 0, 10, 20);
            }

            Toggle itemToggle = dropLang.template.GetComponentInChildren<Toggle>(true);
            if (itemToggle != null) itemToggle.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 70);
        }

        // 3. UI Scale
        GameObject rowScale = CreateSettingsRow("UI 크기 조절", "ui_scale", settingsPanel.transform);
        GameObject sliderScaleObj = UnityEngine.UI.DefaultControls.CreateSlider(new UnityEngine.UI.DefaultControls.Resources());
        sliderScaleObj.name = "Slider_UIScale";
        sliderScaleObj.transform.SetParent(rowScale.transform, false);
        sliderScaleObj.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 60);
        Slider sliderScale = sliderScaleObj.GetComponent<Slider>();
        sliderScale.minValue = 0.5f; sliderScale.maxValue = 1.2f; sliderScale.value = 1.0f;

        // 4. Volume
        GameObject rowVol = CreateSettingsRow("사운드 설정", "ui_volume", settingsPanel.transform);
        GameObject sliderVolObj = UnityEngine.UI.DefaultControls.CreateSlider(new UnityEngine.UI.DefaultControls.Resources());
        sliderVolObj.name = "Slider_Volume";
        sliderVolObj.transform.SetParent(rowVol.transform, false);
        sliderVolObj.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 60);
        Slider sliderVol = sliderVolObj.GetComponent<Slider>();
        sliderVol.minValue = 0f; sliderVol.maxValue = 1f; sliderVol.value = 1f;

        // 5. Fullscreen
        GameObject rowFs = CreateSettingsRow("전체화면", "ui_fullscreen", settingsPanel.transform);
        GameObject toggleObj = UnityEngine.UI.DefaultControls.CreateToggle(new UnityEngine.UI.DefaultControls.Resources());
        toggleObj.name = "Toggle_Fullscreen";
        toggleObj.transform.SetParent(rowFs.transform, false);
        toggleObj.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 60);
        Toggle toggleFs = toggleObj.GetComponent<Toggle>();
        
        Text legacyText = toggleObj.GetComponentInChildren<Text>();
        if (legacyText != null) Object.DestroyImmediate(legacyText.gameObject); // 내부 라벨 제거
        
        Transform bgTrans = toggleObj.transform.Find("Background");
        if (bgTrans != null)
        {
            RectTransform bgRt = bgTrans.GetComponent<RectTransform>();
            if (bgRt != null)
            {
                bgRt.anchorMin = new Vector2(0, 0.5f);
                bgRt.anchorMax = new Vector2(0, 0.5f);
                bgRt.sizeDelta = new Vector2(40, 40); 
                bgRt.anchoredPosition = new Vector2(20, 0); // 좌측 정렬
            }
            Image bgImg = bgTrans.GetComponent<Image>();
            if (bgImg != null) bgImg.color = Color.white;
            
            Transform checkTrans = bgTrans.Find("Checkmark");
            if (checkTrans != null)
            {
                RectTransform checkRt = checkTrans.GetComponent<RectTransform>();
                if (checkRt != null)
                {
                    checkRt.anchorMin = new Vector2(0.5f, 0.5f);
                    checkRt.anchorMax = new Vector2(0.5f, 0.5f);
                    checkRt.anchoredPosition = Vector2.zero;
                    checkRt.sizeDelta = new Vector2(30, 30);
                }
                Image checkImg = checkTrans.GetComponent<Image>();
                if (checkImg != null) checkImg.color = new Color(0.1f, 0.7f, 0.1f, 1f);
            }
        }

        Button btnBack = CreateBtn("Button_Back", "뒤로", "ui_back", settingsPanel.transform);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnBack.onClick, new UnityEngine.Events.UnityAction(pauseManager.CloseSettings));

        // 3. Confirm Popup Panel
        GameObject confirmPanel = new GameObject("ConfirmPopup_Panel", typeof(RectTransform));
        confirmPanel.transform.SetParent(parent, false);
        RectTransform confirmRt = confirmPanel.GetComponent<RectTransform>();
        confirmRt.anchorMin = Vector2.zero; confirmRt.anchorMax = Vector2.one;
        confirmRt.offsetMin = Vector2.zero; confirmRt.offsetMax = Vector2.zero;
        Image confirmBg = confirmPanel.AddComponent<Image>();
        confirmBg.color = new Color(0, 0, 0, 0.99f); // 배경 불투명도 증가

        VerticalLayoutGroup confirmVlg = confirmPanel.AddComponent<VerticalLayoutGroup>();
        confirmVlg.childAlignment = TextAnchor.MiddleCenter;
        confirmVlg.spacing = 30; // 간격 다시 넓힘
        confirmVlg.childControlWidth = false; confirmVlg.childControlHeight = false;
        confirmVlg.childForceExpandWidth = false; confirmVlg.childForceExpandHeight = false;

        GameObject confirmTxtObj = new GameObject("Text_Warning", typeof(RectTransform));
        confirmTxtObj.transform.SetParent(confirmPanel.transform, false);
        confirmTxtObj.GetComponent<RectTransform>().sizeDelta = new Vector2(1000, 200);
        TMPro.TextMeshProUGUI confirmTxt = confirmTxtObj.AddComponent<TMPro.TextMeshProUGUI>();
        confirmTxt.text = "저장하지 않은 게임 내용은 사라집니다.\n저장하시겠습니까?";
        confirmTxt.font = font;
        confirmTxt.fontSize = 50;
        confirmTxt.alignment = TMPro.TextAlignmentOptions.Center;
        confirmTxt.color = Color.white;
        LocalizedText locConfirm = confirmTxtObj.AddComponent<LocalizedText>();
        locConfirm.textKey = "ui_warning_exit";

        Button btnConfirmSave = CreateBtn("Button_ConfirmSave", "저장하기", "ui_save", confirmPanel.transform, 600, 100);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnConfirmSave.onClick, new UnityEngine.Events.UnityAction(pauseManager.ConfirmSaveAndExit));

        Button btnConfirmNoSave = CreateBtn("Button_ConfirmNoSave", "저장하지 않고 나가기", "ui_quit", confirmPanel.transform, 600, 100);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnConfirmNoSave.onClick, new UnityEngine.Events.UnityAction(pauseManager.ConfirmExitWithoutSave));

        // Spacer to separate "Cancel" button
        GameObject confirmSpacer = new GameObject("Spacer", typeof(RectTransform));
        confirmSpacer.transform.SetParent(confirmPanel.transform, false);
        LayoutElement confirmLe = confirmSpacer.AddComponent<LayoutElement>();
        confirmLe.minHeight = 80;

        Button btnConfirmCancel = CreateBtn("Button_ConfirmCancel", "취소", "ui_back", confirmPanel.transform, 600, 100);
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(btnConfirmCancel.onClick, new UnityEngine.Events.UnityAction(pauseManager.CancelConfirm));

        // Assign to Manager
        pauseManager.pausePanel = pausePanel;
        pauseManager.settingsPanel = settingsPanel;
        pauseManager.confirmPopupPanel = confirmPanel;
        pauseManager.resolutionDropdown = dropRes;
        pauseManager.languageDropdown = dropLang;
        pauseManager.volumeSlider = sliderVol;
        pauseManager.fullscreenToggle = toggleFs;
        pauseManager.uiScaleSlider = sliderScale;

        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        confirmPanel.SetActive(false);
    }

    private static TMPro.TMP_FontAsset LoadFont()
    {
        // 1. 커스텀 픽셀 폰트의 SDF 에셋 로드 시도
        TMPro.TMP_FontAsset customFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/PixelFont.asset");
        if (customFont != null)
        {
            return customFont;
        }

        // 2. 없으면 TMP의 기본 폰트(LiberationSans SDF)로 Fallback
        TMPro.TMP_FontAsset defaultFont = Resources.Load<TMPro.TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (defaultFont != null)
        {
            return defaultFont;
        }
        
        return null;
    }

    // ═══════════════════════════════════════════════════════════
    //  유틸리티 — 스프라이트 텍스처를 에셋으로 생성하여 사용
    // ═══════════════════════════════════════════════════════════

    private const string SpriteFolder = "Assets/Sprites/Generated";
    private const string SquareSpritePath = SpriteFolder + "/Square_White.png";
    private const string CircleSpritePath = SpriteFolder + "/Circle_White.png";
    private const string HollowSquareSpritePath = SpriteFolder + "/Square_Hollow_White.png";

    /// <summary>
    /// 흰색 정사각형 스프라이트가 부착된 게임 오브젝트를 생성합니다.
    /// </summary>
    private static GameObject CreateQuadSprite(string name)
    {
        GameObject go = new GameObject(name);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateSquareSprite();
        return go;
    }

    /// <summary>
    /// 흰색 원형 스프라이트가 부착된 게임 오브젝트를 생성합니다.
    /// </summary>
    private static GameObject CreateCircleSprite(string name)
    {
        GameObject go = new GameObject(name);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateCircleSprite();
        return go;
    }

    /// <summary>
    /// 프로젝트에 128x128 흰색 사각형 텍스처 에셋을 생성하거나, 이미 존재하면 로드합니다.
    /// </summary>
    private static Sprite GetOrCreateSquareSprite()
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
        if (existing != null) return existing;

        EnsureFolder(SpriteFolder);

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();

        SaveTextureAsSprite(tex, SquareSpritePath, size);
        return AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
    }

    /// <summary>
    /// 프로젝트에 128x128 빈 정사각형(테두리만 있는) 텍스처 에셋을 생성하거나, 이미 존재하면 로드합니다.
    /// </summary>
    private static Sprite GetOrCreateHollowSquareSprite()
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(HollowSquareSpritePath);
        if (existing != null) return existing;

        EnsureFolder(SpriteFolder);

        const int size = 128;
        const int border = 8;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (x < border || x >= size - border || y < border || y >= size - border)
                    tex.SetPixel(x, y, Color.white);
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();

        SaveTextureAsSprite(tex, HollowSquareSpritePath, size);
        return AssetDatabase.LoadAssetAtPath<Sprite>(HollowSquareSpritePath);
    }

    /// <summary>
    /// 프로젝트에 128x128 흰색 원형 텍스처 에셋을 생성하거나, 이미 존재하면 로드합니다.
    /// </summary>
    private static Sprite GetOrCreateCircleSprite()
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath);
        if (existing != null) return existing;

        EnsureFolder(SpriteFolder);

        const int size = 128;
        float radius = size / 2f;
        Vector2 center = new Vector2(radius, radius);

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                pixels[y * size + x] = dist <= radius ? Color.white : Color.clear;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        SaveTextureAsSprite(tex, CircleSpritePath, size);
        return AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath);
    }

    /// <summary>
    /// Texture2D를 PNG로 인코딩하여 에셋으로 저장하고,
    /// TextureImporter 설정을 Sprite 모드로 변경합니다.
    /// </summary>
    private static void SaveTextureAsSprite(Texture2D tex, string path, int pixelsPerUnit)
    {
        byte[] png = tex.EncodeToPNG();
        System.IO.File.WriteAllBytes(path, png);
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }

    /// <summary>
    /// 지정된 폴더 경로가 존재하지 않으면 재귀적으로 생성합니다.
    /// </summary>
    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;

        string[] parts = folderPath.Split('/');
        string current = parts[0]; // "Assets"
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static void SetupPubArea(GameObject player)
    {
        // ==========================================
        // 1. 야외 술집 외형 (Pub_Exterior) 생성
        // ==========================================
        GameObject pubExterior = new GameObject("Pub_Exterior");
        // 왼쪽 가장자리 고정(-19), 하단 가장자리 고정(2)을 위해 중심점 이동 (-13.0, 6.5)
        pubExterior.transform.position = new Vector3(-13.0f, 9.5f, 0f);

        // 술집 건물 비주얼 (임시 회색 네모)
        GameObject pubBuilding = new GameObject("Building_Visual");
        pubBuilding.transform.SetParent(pubExterior.transform);
        pubBuilding.transform.localPosition = Vector3.zero;
        SpriteRenderer pubSr = pubBuilding.AddComponent<SpriteRenderer>();
        pubSr.sprite = GetOrCreateSquareSprite();
        pubSr.color = new Color(0.4f, 0.3f, 0.2f); // 나무 느낌의 어두운 색
        pubBuilding.transform.localScale = new Vector3(12f, 9f, 1f); // 12x9 크기
        pubSr.sortingOrder = 1;

        // 술집 외곽 콜라이더
        BoxCollider2D pubCol = pubBuilding.AddComponent<BoxCollider2D>();
        pubCol.size = new Vector2(1f, 1f); // 스케일에 맞춰 자동 계산됨

        // 입구 문 오브젝트
        GameObject doorToPub = new GameObject("Door_To_Pub");
        doorToPub.transform.SetParent(pubExterior.transform);
        doorToPub.transform.localPosition = new Vector3(0f, -3.5f, 0f); // 건물 하단 가장자리 (위로 1칸 더 올림)
        doorToPub.layer = LayerMask.NameToLayer("Interactable");
        
        SpriteRenderer doorSr1 = doorToPub.AddComponent<SpriteRenderer>();
        doorSr1.sprite = GetOrCreateSquareSprite();
        doorSr1.color = new Color(0.2f, 0.1f, 0.05f); // 어두운 갈색(문)
        doorToPub.transform.localScale = new Vector3(3f, 2f, 1f); // 좌우 3칸, 위아래 2칸
        doorSr1.sortingOrder = 2;

        BoxCollider2D doorCol1 = doorToPub.AddComponent<BoxCollider2D>();
        doorCol1.isTrigger = true;
        doorCol1.size = new Vector2(1f, 1f);

        TeleportPortal pubPortal = doorToPub.AddComponent<TeleportPortal>();

        // 농장 맵 귀환 스폰 지점
        GameObject spawnFarm = new GameObject("Spawn_Farm");
        spawnFarm.transform.SetParent(pubExterior.transform);
        spawnFarm.transform.localPosition = new Vector3(0f, -6.0f, 0f); // 문에서 충분히 떨어지도록 아래로 배치

        // ==========================================
        // 2. 실내 술집 맵 (Pub_Interior) 생성
        // ==========================================
        GameObject pubInterior = new GameObject("Pub_Interior");
        pubInterior.transform.position = new Vector3(100f, 100f, 0f); // 오프셋 텔레포트 지점

        // 실내 바닥 (32x24)
        GameObject floorObj = new GameObject("Interior_Floor");
        floorObj.transform.SetParent(pubInterior.transform);
        floorObj.transform.localPosition = Vector3.zero;
        SpriteRenderer floorSr = floorObj.AddComponent<SpriteRenderer>();
        floorSr.sprite = GetOrCreateSquareSprite();
        floorSr.color = new Color(0.6f, 0.4f, 0.2f); // 밝은 나무 바닥
        floorObj.transform.localScale = new Vector3(32f, 24f, 1f);
        floorSr.sortingOrder = -10;

        // 실내 벽 콜라이더 (상하좌우 이탈 방지)
        // 펍 실내 벽: 눈에 보이는 윗면/정면 + 충돌을 함께 만든다 (코드는 TestSceneSetupTool.PubWalls.cs)
        BuildPubWalls(pubInterior.transform);

        // 실내 입구 문 오브젝트
        GameObject doorToFarm = new GameObject("Door_To_Farm");
        doorToFarm.transform.SetParent(pubInterior.transform);
        doorToFarm.transform.localPosition = new Vector3(0f, -11.0f, 0f); // 하단 벽 근처 (위로 1칸 더 올림)
        doorToFarm.layer = LayerMask.NameToLayer("Interactable");

        SpriteRenderer doorSr2 = doorToFarm.AddComponent<SpriteRenderer>();
        doorSr2.sprite = GetOrCreateSquareSprite();
        doorSr2.color = new Color(0.2f, 0.1f, 0.05f); // 어두운 갈색(문)
        doorToFarm.transform.localScale = new Vector3(3f, 2f, 1f);
        doorSr2.sortingOrder = 2;

        BoxCollider2D doorCol2 = doorToFarm.AddComponent<BoxCollider2D>();
        doorCol2.isTrigger = true;
        doorCol2.size = new Vector2(1f, 1f);

        TeleportPortal farmPortal = doorToFarm.AddComponent<TeleportPortal>();

        // 실내 스폰 지점
        GameObject spawnPubInterior = new GameObject("Spawn_PubInterior");
        spawnPubInterior.transform.SetParent(pubInterior.transform);
        spawnPubInterior.transform.localPosition = new Vector3(0f, -9.0f, 0f); // 겹치지 않게 충분히 아래로 배치

        // 지하 양조장 연결 계단 (술집 실내 위치)
        GameObject stairsToBrewery = new GameObject("Stairs_To_Brewery");
        stairsToBrewery.transform.SetParent(pubInterior.transform);
        stairsToBrewery.transform.localPosition = new Vector3(PubStairsX, PubStairsY, 0f); // 우측 상단 (세로로 긴 계단)
        stairsToBrewery.layer = LayerMask.NameToLayer("Interactable");
        SpriteRenderer stairsSr = stairsToBrewery.AddComponent<SpriteRenderer>();
        stairsSr.sprite = GetOrCreateSquareSprite();
        stairsSr.color = Color.black;
        stairsToBrewery.transform.localScale = new Vector3(PubStairsWidth, PubStairsHeight, 1f);
        stairsSr.sortingOrder = 1;
        AddStairSteps(stairsToBrewery.transform);
        BoxCollider2D stairsDownCol = stairsToBrewery.AddComponent<BoxCollider2D>();
        stairsDownCol.isTrigger = true;
        stairsDownCol.size = new Vector2(1f, 1f);
        TeleportPortal stairsDownPortal = stairsToBrewery.AddComponent<TeleportPortal>();

        GameObject spawnPubStairs = new GameObject("Spawn_PubInterior_Stairs");
        spawnPubStairs.transform.SetParent(pubInterior.transform);
        spawnPubStairs.transform.localPosition = new Vector3(PubStairsX, PubStairsSpawnY, 0f); // 계단 아래쪽 끝 바로 앞(겹치지 않게 여유 거리)

        // 펍 바 (오른쪽 위 계단을 가리지 않는 ㄴ자 카운터와 의자). 코드는 TestSceneSetupTool.PubBar.cs
        BuildPubBar(pubInterior.transform);

        // 술통 배송 설비 (북쪽 벽의 벨트/승강기 문, 그 앞의 술통 선반 4칸). 코드는 TestSceneSetupTool.KegDelivery.cs
        BuildPubKegStation(pubInterior.transform);

        // ==========================================
        // 3. 지하 양조장 (Brewery_Basement) 생성
        // ==========================================
        GameObject breweryBasement = new GameObject("Brewery_Basement");
        breweryBasement.transform.position = new Vector3(100f, 50f, 0f); // 오프셋 위치

        // 바닥 (크기와 위치는 TestSceneSetupTool.Brewery.cs의 Brewery* 상수를 따른다)
        GameObject brFloor = new GameObject("Brewery_Floor");
        brFloor.transform.SetParent(breweryBasement.transform);
        brFloor.transform.localPosition = new Vector3(BreweryCenterX, BreweryCenterY, 0f);
        SpriteRenderer brFloorSr = brFloor.AddComponent<SpriteRenderer>();
        brFloorSr.sprite = GetOrCreateSquareSprite();
        brFloorSr.color = new Color(0.2f, 0.2f, 0.25f); // 어둡고 서늘한 석조 바닥 느낌
        brFloor.transform.localScale = new Vector3(BreweryWidth, BreweryHeight, 1f);
        brFloorSr.sortingOrder = -10;

        // 벽 (상하좌우)
        CreateWall(breweryBasement.transform, "Wall_Top", new Vector3(BreweryCenterX, BreweryTop + 0.5f, 0f), new Vector2(BreweryWidth + 2f, 1f));
        CreateWall(breweryBasement.transform, "Wall_Bottom", new Vector3(BreweryCenterX, BreweryBottom - 0.5f, 0f), new Vector2(BreweryWidth + 2f, 1f));
        CreateWall(breweryBasement.transform, "Wall_Left", new Vector3(BreweryLeft - 0.5f, BreweryCenterY, 0f), new Vector2(1f, BreweryHeight));
        CreateWall(breweryBasement.transform, "Wall_Right", new Vector3(BreweryRight + 0.5f, BreweryCenterY, 0f), new Vector2(1f, BreweryHeight));

        // 양조장 -> 술집으로 올라가는 계단
        GameObject stairsToPub = new GameObject("Stairs_To_Pub");
        stairsToPub.transform.SetParent(breweryBasement.transform);
        stairsToPub.transform.localPosition = new Vector3(BreweryStairsCenter.x, BreweryStairsCenter.y, 0f); // 우측 상단 모서리 (그 왼쪽이 술통 승강기)
        stairsToPub.layer = LayerMask.NameToLayer("Interactable");
        SpriteRenderer stairsUpSr = stairsToPub.AddComponent<SpriteRenderer>();
        stairsUpSr.sprite = GetOrCreateSquareSprite();
        stairsUpSr.color = new Color(0.1f, 0.1f, 0.1f); // 어두운 색
        stairsToPub.transform.localScale = new Vector3(BreweryStairsSize.x, BreweryStairsSize.y, 1f);
        stairsUpSr.sortingOrder = 1;
        BoxCollider2D stairsUpCol = stairsToPub.AddComponent<BoxCollider2D>();
        stairsUpCol.isTrigger = true;
        stairsUpCol.size = new Vector2(1f, 1f);
        TeleportPortal stairsUpPortal = stairsToPub.AddComponent<TeleportPortal>();

        GameObject spawnBrewery = new GameObject("Spawn_Brewery");
        spawnBrewery.transform.SetParent(breweryBasement.transform);
        spawnBrewery.transform.localPosition = new Vector3(BreweryStairsCenter.x, BreweryStairsCenter.y - 2.75f, 0f); // 계단 앞 (겹치지 않게 여유 거리)

        // 발효통(벽을 따라), 컨베이어 벨트, 끓임 솥 3개, 양조 UI를 만든다. 코드는 TestSceneSetupTool.Brewery.cs
        BuildBrewery(breweryBasement.transform);

        // 진짜 2D 조명 연출 (상단 3개, 중앙 3개, 하단 3개 - 총 9개). 넓어진 방에 맞춰 간격과 반경을 키웠다.
        float[] lightXPositions = { -11f, 0f, 11f };
        float[] lightYPositions = { BreweryTop - 2f, BreweryCenterY, BreweryBottom + 2f };

        foreach (float ly in lightYPositions)
        {
            foreach (float lx in lightXPositions)
            {
                GameObject lightObj = new GameObject($"PointLight2D_{lx}_{ly}");
                lightObj.transform.SetParent(breweryBasement.transform);
                lightObj.transform.localPosition = new Vector3(lx, ly, 0f);
                
                UnityEngine.Rendering.Universal.Light2D light2D = lightObj.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
                light2D.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
                light2D.color = new Color(1f, 0.7f, 0.4f); // 따뜻한 주황색 톤
                light2D.intensity = 1.2f;
                light2D.pointLightOuterRadius = 8.5f; // 빛이 퍼지는 최대 반경
                light2D.pointLightInnerRadius = 1f; // 빛이 가장 밝은 중심 반경
            }
        }

        // ==========================================
        // 4. 포탈 참조 세팅 및 카메라 바운드 설정
        // ==========================================
        // [농장 -> 술집 실내]
        pubPortal.targetSpawnPoint = spawnPubInterior.transform;
        pubPortal.lockCameraBounds = false; // 실내에서도 맵 바운더리에 갇히지 않게 함
        pubPortal.targetCameraMin = new Vector2(100f - 16f, 100f - 12f);
        pubPortal.targetCameraMax = new Vector2(100f + 16f, 100f + 12f);
        pubPortal.targetCameraSize = 10.5f; // 실내 줌인 (아주 약하게)
        pubPortal.requireInteractKey = true;
        pubPortal.promptText = "[E] Enter";

        // [술집 실내 -> 농장]
        farmPortal.targetSpawnPoint = spawnFarm.transform;
        farmPortal.lockCameraBounds = false;
        farmPortal.targetCameraMin = new Vector2(-40f, -40f);
        farmPortal.targetCameraMax = new Vector2(40f, 40f);
        farmPortal.targetCameraSize = 12f; // 야외 줌아웃
        farmPortal.requireInteractKey = true;
        farmPortal.promptText = "[E] Exit";

        // [술집 실내 -> 지하 양조장]
        stairsDownPortal.targetSpawnPoint = spawnBrewery.transform;
        stairsDownPortal.lockCameraBounds = false; // 맵 바운더리에 갇히지 않게 함
        stairsDownPortal.targetCameraMin = new Vector2(100f + BreweryLeft, 50f + BreweryBottom);
        stairsDownPortal.targetCameraMax = new Vector2(100f + BreweryRight, 50f + BreweryTop);
        stairsDownPortal.targetCameraSize = 10.5f; // 실내 줌인 (아주 약하게)
        stairsDownPortal.requireInteractKey = true;
        stairsDownPortal.promptText = "[E] Go Down";

        // [지하 양조장 -> 술집 실내]
        stairsUpPortal.targetSpawnPoint = spawnPubStairs.transform;
        stairsUpPortal.lockCameraBounds = false; // 맵 바운더리에 갇히지 않게 함
        stairsUpPortal.targetCameraMin = new Vector2(100f - 16f, 100f - 12f);
        stairsUpPortal.targetCameraMax = new Vector2(100f + 16f, 100f + 12f);
        stairsUpPortal.targetCameraSize = 10.5f; // 실내 줌인 (아주 약하게)
        stairsUpPortal.requireInteractKey = true;
        stairsUpPortal.promptText = "[E] Go Up";

        // ==========================================
        // 4. 펍 앞 공터 주차장 (PubParkingManager) 생성
        // ==========================================
        GameObject parkingMgrObj = new GameObject("PubParkingManager");
        parkingMgrObj.transform.SetParent(pubExterior.transform);
        parkingMgrObj.transform.localPosition = new Vector3(0f, 12f, 0f); // 건물 위쪽 공터

        PubParkingManager parkingMgr = parkingMgrObj.AddComponent<PubParkingManager>();
        
        // Entrance & Exit Nodes
        GameObject entranceNode = new GameObject("Entrance_Node");
        entranceNode.transform.SetParent(parkingMgrObj.transform);
        entranceNode.transform.localPosition = new Vector3(8.75f, 0f, 0f); // 동쪽 입구 통로 (월드 x = -4.25)
        parkingMgr.entranceNode = entranceNode.transform;

        GameObject exitNode = new GameObject("Exit_Node");
        exitNode.transform.SetParent(parkingMgrObj.transform);
        exitNode.transform.localPosition = new Vector3(-8.75f, 0f, 0f); // 서쪽 출구 통로 (월드 x = -21.75)
        parkingMgr.exitNode = exitNode.transform;

        BuildParkingLot(parkingMgrObj.transform, parkingMgr);
    }

    // ═══════════════════════════════════════════════════════════
    //  주차장 (10칸) - 아래 줄 5 + 가운데 줄 5
    //  좌표는 모두 월드 좌표. 칸 폭 3, 차는 칸 중앙에 주차.
    //
    //          │   북측 레인 y=26.75  │
    //   y 25.3 │  ┌──┬──┬──┬──┬──┐  │
    //          │  │A1│A2│A3│A4│A5│  │  가운데 줄 (아래를 보며 주차, 북측 레인에서 진입)
    //   y 21.7 │  ├──┼──┼──┼──┼──┤  │
    //          │  │B1│B2│B3│B4│B5│  │  아래 줄 (위를 보며 주차, 남측 레인에서 진입)
    //   y 18.1 │  └──┴──┴──┴──┴──┘  │
    //          │   남측 레인 y=16.05  │
    //   y 14   │      [ 펍 건물 ]     │
    // ═══════════════════════════════════════════════════════════
    private static void BuildParkingLot(Transform lotParent, PubParkingManager mgr)
    {
        const float MidBlockBottom = 18.1f, MidBlockTop = 25.3f, MidDivideY = 21.7f;
        const float LaneSouthY = 16.05f, LaneNorthY = 26.75f;
        const float RowBY = 19.9f, RowAY = 23.5f;
        // 입/출구 통로 x: 주차 블록 바깥 선(-20.5 / -5.5)과 주차장 경계(-23 / -3)의 한가운데
        const float EnterCorridorX = -4.25f;

        // 흰색 칸 구분선만 그린다 (바닥 색, 주차장 바깥 테두리는 그리지 않음)
        Transform lines = new GameObject("Parking_Lines").transform;
        lines.SetParent(lotParent, true);
        float midHeight = MidBlockTop - MidBlockBottom;

        for (int k = 0; k <= 5; k++) // 가운데 블록 세로 구분선 (A/B 줄 공통)
        {
            CreateLotLine(lines, $"Mid_Divider_{k}", new Vector2(-20.5f + 3f * k, (MidBlockBottom + MidBlockTop) * 0.5f),
                new Vector2(1f, midHeight), false);
        }
        CreateLotLine(lines, "Mid_Horizontal", new Vector2(-13f, MidDivideY), new Vector2(15f, 1f), true);

        // 진입/진출 레인 중심선
        GameObject laneSouth = new GameObject("Lane_South");
        laneSouth.transform.SetParent(lotParent, true);
        laneSouth.transform.position = new Vector3(EnterCorridorX, LaneSouthY, 0f);
        mgr.laneSouthNode = laneSouth.transform;

        GameObject laneNorth = new GameObject("Lane_North");
        laneNorth.transform.SetParent(lotParent, true);
        laneNorth.transform.position = new Vector3(EnterCorridorX, LaneNorthY, 0f);
        mgr.laneNorthNode = laneNorth.transform;

        // 주차칸 10개. 입구(동쪽)에서 가까운 칸부터 번호를 매겨 먼저 채운다.
        int n = 1;
        for (int k = 0; k < 5; k++) AddParkingSlot(lotParent, mgr, ref n, -7f - 3f * k, RowBY, 0f, ParkingLane.South);   // 아래 줄 B
        for (int k = 0; k < 5; k++) AddParkingSlot(lotParent, mgr, ref n, -7f - 3f * k, RowAY, 180f, ParkingLane.North); // 가운데 줄 A
    }

    private static void AddParkingSlot(Transform parent, PubParkingManager mgr, ref int number, float x, float y, float zRot, ParkingLane lane)
    {
        GameObject slotObj = new GameObject($"Slot_{number:00}");
        slotObj.transform.SetParent(parent, true);
        slotObj.transform.position = new Vector3(x, y, 0f);
        slotObj.transform.rotation = Quaternion.Euler(0f, 0f, zRot); // 0=위를 보며, 180=아래를 보며 주차
        number++;

        ParkingSlot pSlot = new ParkingSlot();
        pSlot.spot = slotObj.transform;
        pSlot.lane = lane;
        mgr.slots.Add(pSlot);
    }

    /// <summary>흰색 주차선 한 줄. horizontal이면 size.x가 길이, 아니면 size.y가 길이이고 반대쪽 두께는 0.12로 고정.</summary>
    private static void CreateLotLine(Transform parent, string name, Vector2 center, Vector2 size, bool horizontal)
    {
        const float Thickness = 0.12f;
        GameObject line = CreateQuadSprite(name);
        line.transform.SetParent(parent, true);
        line.transform.position = new Vector3(center.x, center.y, 0f);
        line.transform.localScale = horizontal ? new Vector3(size.x, Thickness, 1f) : new Vector3(Thickness, size.y, 1f);
        SpriteRenderer sr = line.GetComponent<SpriteRenderer>();
        sr.color = Color.white;
        sr.sortingOrder = -7; // 바닥 위
    }

    private static void CreateWall(Transform parent, string name, Vector3 localPos, Vector2 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent);
        wall.transform.localPosition = localPos;
        BoxCollider2D col = wall.AddComponent<BoxCollider2D>();
        col.size = size;
    }

    private static void CreateCarSystem()
    {
        GameObject carSystem = new GameObject("CarSystem");

        // 1. 템플릿 자동차 생성 (비활성화)
        GameObject carTemplate = new GameObject("Car_Prefab");
        carTemplate.transform.SetParent(carSystem.transform);
        carTemplate.SetActive(false);

        SpriteRenderer sr = carTemplate.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateSquareSprite();
        sr.color = new Color(0.2f, 0.4f, 0.8f); // 파란색 차
        carTemplate.transform.localScale = new Vector3(1.5f, 2.5f, 1f);
        sr.sortingOrder = 5;

        BoxCollider2D col = carTemplate.AddComponent<BoxCollider2D>();
        col.size = new Vector2(1f, 1f);

        Rigidbody2D rb = carTemplate.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        CarAI ai = carTemplate.AddComponent<CarAI>();
        ai.normalSpeed = 6f;

        // 2. 교차로 통제 시스템 (Intersection Manager) 및 Stop Line 생성
        // --- NPC 태그 추가 ---
        SerializedObject tagManager = new SerializedObject(UnityEditor.AssetDatabase.LoadMainAssetAtPath("ProjectSettings/TagManager.asset"));
        SerializedProperty tagsProp = tagManager.FindProperty("tags");
        bool hasNPCTag = false;
        for (int i = 0; i < tagsProp.arraySize; i++)
        {
            if (tagsProp.GetArrayElementAtIndex(i).stringValue == "NPC")
            {
                hasNPCTag = true;
                break;
            }
        }
        if (!hasNPCTag)
        {
            tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
            tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = "NPC";
            tagManager.ApplyModifiedProperties();
            Debug.Log("NPC 태그를 추가했습니다.");
        }

        // --- 기존 교차로 관리자 및 생성 ---
        GameObject intersectionMain = new GameObject("Intersection_Main");
        intersectionMain.transform.SetParent(carSystem.transform);
        intersectionMain.transform.position = new Vector3(0.5f, 0.5f, 0f);
        IntersectionManager im = intersectionMain.AddComponent<IntersectionManager>();

        // 교차로 통과 감지 구역 (스크립트 없이 10x10의 단순 영역으로 지정해도 되지만, 관리자에서 Bounds로 처리하므로 콜라이더 불필요)
        // 삭제 완료

        // Stop Line 및 시각적 표지판 생성 헬퍼 함수
        void CreateStopLine(string lineName, Vector2 pos, Vector2 size, Vector2 signPos)
        {
            // 1. 도로 위의 흰색 정지선 (White Stop Line)
            GameObject lineObj = new GameObject(lineName + "_Line");
            lineObj.transform.SetParent(intersectionMain.transform);
            lineObj.transform.position = pos;
            SpriteRenderer lineSr = lineObj.AddComponent<SpriteRenderer>();
            lineSr.sprite = GetOrCreateSquareSprite();
            lineSr.color = Color.white;
            lineSr.sortingOrder = 1; // 도로(타일맵) 위, 차량/표지판 아래
            lineObj.transform.localScale = new Vector3(size.x, size.y, 1f);

            // 2. 도로 옆 시각적 STOP 표지판 (Red Stop Sign)
            GameObject signObj = new GameObject(lineName + "_Sign");
            signObj.transform.SetParent(intersectionMain.transform);
            signObj.transform.position = signPos;
            SpriteRenderer signSr = signObj.AddComponent<SpriteRenderer>();
            signSr.sprite = GetOrCreateSquareSprite();
            signSr.color = Color.red;
            signSr.sortingOrder = 3;
            signObj.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
        }

        // 교차로 중심 (0.5, 0.5) 기준 거리 4.5f 위치에 정지선 배치 및 초기 STOP 표지판 생성
        CreateStopLine("StopLine_Up", new Vector2(1.75f, -4.0f), new Vector2(2.5f, 0.4f), new Vector2(3.25f, -4.0f));
        CreateStopLine("StopLine_Down", new Vector2(-0.75f, 5.0f), new Vector2(2.5f, 0.4f), new Vector2(-2.25f, 5.0f));
        CreateStopLine("StopLine_Right", new Vector2(-4.0f, -0.75f), new Vector2(0.4f, 2.5f), new Vector2(-4.0f, -2.25f));
        CreateStopLine("StopLine_Left", new Vector2(5.0f, 1.75f), new Vector2(0.4f, 2.5f), new Vector2(5.0f, 3.25f));

        // 3. 맵의 4방향 끝(도로 위)에 스포너 배치 
        CreateCarSpawner(carSystem.transform, "Spawner_Up", new Vector2(1.75f, -40f), Vector2.up, carTemplate);
        CreateCarSpawner(carSystem.transform, "Spawner_Down", new Vector2(-0.75f, 40f), Vector2.down, carTemplate);
        CreateCarSpawner(carSystem.transform, "Spawner_Right", new Vector2(-40f, -0.75f), Vector2.right, carTemplate);
        CreateCarSpawner(carSystem.transform, "Spawner_Left", new Vector2(40f, 1.75f), Vector2.left, carTemplate);
        
        // --- 캐나다 구스 생성 (대장 + 아기 구스 1~2마리) ---
        GameObject geeseFlock = new GameObject("CanadaGeese_Flock");
        Vector2 spawnArea = new Vector2(-5f, 5f); // 교차로 좌측 상단 풀밭 지역

        // 1. 대장 생성
        GameObject leaderObj = new GameObject("CanadaGoose_Leader");
        leaderObj.tag = "NPC";
        leaderObj.transform.SetParent(geeseFlock.transform);
        leaderObj.transform.position = spawnArea;

        SpriteRenderer leaderSr = leaderObj.AddComponent<SpriteRenderer>();
        leaderSr.sprite = GetOrCreateSquareSprite();
        leaderSr.color = new Color(0.2f, 0.15f, 0.1f); // 대장은 진한 고동색
        leaderObj.transform.localScale = new Vector3(0.7f, 0.7f, 1f); 

        CircleCollider2D leaderCol = leaderObj.AddComponent<CircleCollider2D>();
        leaderCol.radius = 0.5f;
        leaderCol.isTrigger = false;

        Rigidbody2D leaderRb = leaderObj.AddComponent<Rigidbody2D>();
        leaderRb.bodyType = RigidbodyType2D.Dynamic; // 건물과 충돌 (Dynamic)
        leaderRb.gravityScale = 0f;
        leaderRb.linearDamping = 10f; // 마찰력 (미끄러짐 방지)
        leaderRb.mass = 10f; // 대장은 무거워서 안 밀림
        leaderRb.freezeRotation = true;

        CanadaGoose leaderGoose = leaderObj.AddComponent<CanadaGoose>();
        leaderGoose.flockAnchor = spawnArea;
        leaderGoose.wanderRadius = 3f;
        // 건물 사이를 피해 교차로 주변을 빙 도는 순찰 경로 지정
        leaderGoose.waypoints = new Vector2[] {
            new Vector2(-4f, 4f),
            new Vector2(5f, 4f),
            new Vector2(5f, -4f),
            new Vector2(-4f, -4f)
        };
        leaderObj.layer = LayerMask.NameToLayer("Interactable");

        // 2. 아기 구스 1~2마리 생성 (대장 따라다님)
        int numFollowers = Random.Range(1, 3);
        
        for (int i = 0; i < numFollowers; i++)
        {
            GameObject gooseObj = new GameObject("CanadaGoose_Baby_" + i);
            gooseObj.tag = "NPC";
            gooseObj.transform.SetParent(geeseFlock.transform);
            gooseObj.transform.position = spawnArea + Random.insideUnitCircle * 1.5f;

            SpriteRenderer gooseSr = gooseObj.AddComponent<SpriteRenderer>();
            gooseSr.sprite = GetOrCreateSquareSprite();
            gooseSr.color = new Color(0.35f, 0.25f, 0.15f); // 아기 구스는 밝은 갈색
            gooseObj.transform.localScale = new Vector3(0.5f, 0.5f, 1f); 

            CircleCollider2D gooseCol = gooseObj.AddComponent<CircleCollider2D>();
            gooseCol.radius = 0.5f;
            gooseCol.isTrigger = false;

            Rigidbody2D gooseRb = gooseObj.AddComponent<Rigidbody2D>();
            gooseRb.bodyType = RigidbodyType2D.Dynamic; // 건물과 충돌 (Dynamic)
            gooseRb.gravityScale = 0f;
            gooseRb.linearDamping = 10f; // 마찰력
            gooseRb.mass = 1f;
            gooseRb.freezeRotation = true;

            CanadaGoose goose = gooseObj.AddComponent<CanadaGoose>();
            goose.leader = leaderGoose;
            goose.wanderRadius = 3.0f; // 3칸 반경 내에서 꽤 자유롭게 돌아다님
            goose.waypoints = leaderGoose.waypoints; // 쫄따구들도 동일한 순찰 경로 공유
            gooseObj.layer = LayerMask.NameToLayer("Interactable");
        }
    }

    private static void CreateCarSpawner(Transform parent, string name, Vector2 pos, Vector2 dir, GameObject prefab)
    {
        GameObject spawner = new GameObject(name);
        spawner.transform.SetParent(parent);
        spawner.transform.position = pos;

        CarSpawner cs = spawner.AddComponent<CarSpawner>();
        cs.carPrefab = prefab;
        cs.spawnDirection = dir;
        cs.minSpawnInterval = 8f; // 차량 생성 빈도 감소 (최소 대기시간 늘림)
        cs.maxSpawnInterval = 15f; // 최대 대기시간 늘림
    }

    [MenuItem("Tools/Farmtender/Setup Main Menu Scene")]
    public static void SetupMainMenuScene()
    {
        // 0. 현재 작업 중인 씬(농장 씬) 경로 저장
        string currentScenePath = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path;
        string currentSceneName = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().name;

        // [Fix] 이 메뉴("Setup Main Menu Scene")를 MainMenuScene이 이미 열려있는
        // 상태에서 다시 실행하면, "현재 활성 씬"이 MainMenuScene 자신이 되어버려서
        // MainMenuController.gameSceneName에 "MainMenuScene"이 그대로 저장되는
        // 문제가 있었음. 그 결과 "새 게임"을 눌러도 게임 씬이 아니라 메인메뉴
        // 자기 자신을 다시 로드해서 눌러도 아무 반응이 없는 것처럼 보임
        // (사용자 재현: "새게임 눌렀는데 안먹혀"). 현재 씬이 MainMenuScene 자신이면
        // 무조건 기본 게임 씬으로 대체한다.
        // [변경] 기본 게임 씬을 SampleScene에서 생성형 테스트 씬(TestScene)으로 변경.
        bool isCurrentSceneMainMenuItself = currentSceneName == "MainMenuScene" ||
            currentScenePath == "Assets/Scenes/MainMenuScene.unity";

        if (string.IsNullOrEmpty(currentScenePath) || isCurrentSceneMainMenuItself)
        {
            currentScenePath = TestScenePath;
            currentSceneName = TestSceneName;
        }

        // 1. 현재 씬 저장 여부 확인
        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        // 2. 새 씬 생성
        UnityEngine.SceneManagement.Scene newScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);

        // 3. 메인 카메라 세팅
        GameObject mainCamObj = new GameObject("Main Camera");
        mainCamObj.tag = "MainCamera";
        Camera cam = mainCamObj.AddComponent<Camera>();
        cam.backgroundColor = new Color(0.1f, 0.2f, 0.15f); // 어두운 녹색 톤
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.orthographic = true;
        cam.orthographicSize = 5f;

        // 4. UI 캔버스 생성
        GameObject canvasObj = new GameObject("MainMenu_Canvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        
        UnityEngine.UI.CanvasScaler scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        // EventSystem
        GameObject eventSystemObj = new GameObject("EventSystem");
        eventSystemObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
        eventSystemObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

        // 5. 타이틀 (FARMTENDER)
        GameObject titleObj = new GameObject("TitleText");
        titleObj.transform.SetParent(canvasObj.transform, false);
        UnityEngine.UI.Text titleText = titleObj.AddComponent<UnityEngine.UI.Text>();
        titleText.text = "FARMTENDER";
        titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        titleText.fontSize = 120;
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.color = new Color(1f, 0.9f, 0.6f); // 황금색/아이보리
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.sizeDelta = new Vector2(1000, 200);
        titleRect.anchoredPosition = new Vector2(0, 300);

        // 서브타이틀 (v0.1)
        GameObject subObj = new GameObject("SubtitleText");
        subObj.transform.SetParent(canvasObj.transform, false);
        UnityEngine.UI.Text subText = subObj.AddComponent<UnityEngine.UI.Text>();
        subText.text = "v0.1";
        subText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        subText.fontSize = 40;
        subText.alignment = TextAnchor.MiddleCenter;
        subText.color = Color.white;
        RectTransform subRect = subObj.GetComponent<RectTransform>();
        subRect.sizeDelta = new Vector2(400, 100);
        subRect.anchoredPosition = new Vector2(0, 180);

        // 6. 메뉴 버튼 그룹 (VerticalLayoutGroup)
        GameObject btnGroupObj = new GameObject("Menu_ButtonGroup");
        btnGroupObj.transform.SetParent(canvasObj.transform, false);
        UnityEngine.UI.VerticalLayoutGroup vlg = btnGroupObj.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 30;
        vlg.childControlHeight = false;
        vlg.childControlWidth = false;
        
        RectTransform groupRect = btnGroupObj.GetComponent<RectTransform>();
        groupRect.sizeDelta = new Vector2(400, 500);
        groupRect.anchoredPosition = new Vector2(0, -100);

        // 버튼 생성 헬퍼 함수
        System.Func<string, string, UnityEngine.UI.Button> CreateButton = (name, text) => {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(btnGroupObj.transform, false);
            UnityEngine.UI.Image btnImg = btnObj.AddComponent<UnityEngine.UI.Image>();
            btnImg.color = new Color(0.2f, 0.2f, 0.2f, 0.9f);
            UnityEngine.UI.Button btn = btnObj.AddComponent<UnityEngine.UI.Button>();
            
            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.sizeDelta = new Vector2(300, 80);

            GameObject txtObj = new GameObject("Text");
            txtObj.transform.SetParent(btnObj.transform, false);
            UnityEngine.UI.Text t = txtObj.AddComponent<UnityEngine.UI.Text>();
            t.text = text;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 36;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.sizeDelta = Vector2.zero;
            txtRect.anchoredPosition = Vector2.zero;

            return btn;
        };

        UnityEngine.UI.Button btnNewGame = CreateButton("Btn_NewGame", "새 게임");
        UnityEngine.UI.Button btnContinue = CreateButton("Btn_Continue", "이어하기");
        UnityEngine.UI.Button btnSettings = CreateButton("Btn_Settings", "환경설정");
        UnityEngine.UI.Button btnQuit = CreateButton("Btn_Quit", "게임 종료");

        // 7. 환경설정 패널 (임시)
        GameObject settingsPanel = new GameObject("SettingsMenu_Panel");
        settingsPanel.transform.SetParent(canvasObj.transform, false);
        UnityEngine.UI.Image panelImg = settingsPanel.AddComponent<UnityEngine.UI.Image>();
        panelImg.color = new Color(0.1f, 0.1f, 0.1f, 0.95f);
        RectTransform panelRect = settingsPanel.GetComponent<RectTransform>();
        panelRect.sizeDelta = new Vector2(800, 600);
        panelRect.anchoredPosition = Vector2.zero;

        GameObject settingsTxtObj = new GameObject("Title");
        settingsTxtObj.transform.SetParent(settingsPanel.transform, false);
        UnityEngine.UI.Text settingsTxt = settingsTxtObj.AddComponent<UnityEngine.UI.Text>();
        settingsTxt.text = "환경설정 (준비중)";
        settingsTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        settingsTxt.fontSize = 50;
        settingsTxt.alignment = TextAnchor.MiddleCenter;
        settingsTxt.color = Color.white;
        settingsTxtObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 200);
        settingsTxtObj.GetComponent<RectTransform>().sizeDelta = new Vector2(400, 100);

        GameObject btnCloseObj = new GameObject("Btn_Close");
        btnCloseObj.transform.SetParent(settingsPanel.transform, false);
        UnityEngine.UI.Image closeImg = btnCloseObj.AddComponent<UnityEngine.UI.Image>();
        closeImg.color = Color.red;
        UnityEngine.UI.Button btnClose = btnCloseObj.AddComponent<UnityEngine.UI.Button>();
        btnCloseObj.GetComponent<RectTransform>().sizeDelta = new Vector2(200, 60);
        btnCloseObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -200);

        GameObject closeTxtObj = new GameObject("Text");
        closeTxtObj.transform.SetParent(btnCloseObj.transform, false);
        UnityEngine.UI.Text closeTxt = closeTxtObj.AddComponent<UnityEngine.UI.Text>();
        closeTxt.text = "닫기";
        closeTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        closeTxt.fontSize = 30;
        closeTxt.alignment = TextAnchor.MiddleCenter;
        closeTxt.color = Color.white;
        closeTxtObj.GetComponent<RectTransform>().sizeDelta = new Vector2(200, 60);
        
        settingsPanel.SetActive(false); // 비활성화

        // 8. MainMenuManager 세팅
        GameObject managerObj = new GameObject("MainMenuManager");
        MainMenuController controller = managerObj.AddComponent<MainMenuController>();
        controller.gameSceneName = currentSceneName; // 메인 농장 씬 이름 자동 적용
        controller.btnNewGame = btnNewGame;
        controller.btnContinue = btnContinue;
        controller.btnSettings = btnSettings;
        controller.btnQuit = btnQuit;
        controller.settingsPanel = settingsPanel;
        controller.btnCloseSettings = btnClose;

        // 9. 씬 저장
        if (!System.IO.Directory.Exists("Assets/Scenes"))
        {
            System.IO.Directory.CreateDirectory("Assets/Scenes");
        }
        string scenePath = "Assets/Scenes/MainMenuScene.unity";
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(newScene, scenePath);

        // 10. Build Settings 갱신
        UnityEditor.EditorBuildSettingsScene[] originalScenes = UnityEditor.EditorBuildSettings.scenes;
        System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene> newScenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>();
        
        newScenes.Add(new UnityEditor.EditorBuildSettingsScene(scenePath, true));
        
        bool hasGameScene = false;
        foreach (var s in originalScenes)
        {
            if (s.path == scenePath) continue; 
            newScenes.Add(s);
            if (s.path == currentScenePath) hasGameScene = true;
        }

        if (!hasGameScene)
        {
            newScenes.Add(new UnityEditor.EditorBuildSettingsScene(currentScenePath, true));
        }

        UnityEditor.EditorBuildSettings.scenes = newScenes.ToArray();

        Debug.Log($"MainMenuScene 생성 및 Build Settings 등록 완료! (연결된 게임 씬: {currentSceneName}) 현재 씬이 MainMenuScene으로 변경되었습니다.");
    }
}
