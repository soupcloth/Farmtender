using UnityEngine;
using System.IO;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    // [Fix #1] MainMenuController가 저장 파일 존재 여부를 확인할 때도 같은 경로를 쓰도록
    // static 프로퍼티로 노출 (기존에는 MainMenuController가 "GameData.json"이라는
    // 다른 파일명을 하드코딩해서 실제 저장 파일(SaveData.json)과 어긋나 있었음).
    public static string SaveFilePath => Application.persistentDataPath + "/SaveData.json";

    private string SavePath => SaveFilePath;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // [Fix #1] "이어하기" 버튼을 누르면 MainMenuController가 PlayerPrefs["IsNewGame"]=0을
        // 저장하고 게임 씬을 로드하지만, 그 값을 읽어서 실제로 LoadGame()을 호출하는 코드가
        // 어디에도 없었음(기존에는 F9를 눌러야만 로드됨).
        //
        // [Fix - 메인메뉴 나가기 대응] 처음엔 이 처리를 Start()에서 한 번만 했는데,
        // SaveManager는 DontDestroyOnLoad라서 Start()는 오브젝트 생애주기 동안 딱 한 번만
        // 실행된다. "메인메뉴로 나가기"가 실제 씬 전환으로 구현된 지금은, 메인메뉴 →
        // 이어하기 → 게임씬 → 메인메뉴로 나가기 → 다시 이어하기 처럼 같은 플레이 세션
        // 안에서 게임 씬에 여러 번 재진입할 수 있는데, Start()는 그 두 번째부터는 전혀
        // 호출되지 않아 "이어하기"가 먹통이 됨. 게임 씬이 로드될 때마다(재진입 포함)
        // 검사하도록 SceneManager.sceneLoaded 이벤트로 옮긴다.
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Debug.Log($"[DIAG] SaveManager.OnSceneLoaded: {scene.name} (mode: {mode})");
        // 메인메뉴 씬 자체로 돌아온 것은 "게임 씬 진입"이 아니므로 무시.
        if (scene.name == "MainMenuScene") return;
        CheckAndAutoLoad();
    }

    // 에디터에서 MainMenuScene을 거치지 않고 게임 씬을 바로 Play하는 경우, Unity의
    // SceneManager.sceneLoaded가 "맨 처음 활성화된 씬"에 대해서는 호출되지 않는
    // 경우가 있어(진입 시점이 SceneManager 이벤트 파이프라인이 준비되기 전일 수 있음)
    // Start()에서도 한 번 더 검사한다. LoadGame()은 몇 번 호출돼도 같은 결과를
    // 내는(idempotent) 안전한 동작이라 sceneLoaded와 겹쳐 두 번 불려도 문제없다.
    private void Start()
    {
        CheckAndAutoLoad();
    }

    private void CheckAndAutoLoad()
    {
        bool isNewGame = PlayerPrefs.GetInt("IsNewGame", 1) == 1;
        Debug.Log($"[DIAG] CheckAndAutoLoad: isNewGame={isNewGame}");
        if (!isNewGame)
        {
            Debug.Log("[DIAG] LoadGame() 호출 직전");
            LoadGame();
            Debug.Log("[DIAG] LoadGame() 호출 직후 (정상 반환됨)");

            // [Fix] PlayerPrefs는 유니티 에디터를 완전히 재시작해도, 심지어 씬을
            // "Setup Test Scene" 도구로 통째로 재생성해도 그대로 남아있는 값이다.
            // "이어하기"를 한 번이라도 누르면 IsNewGame이 0으로 계속 박혀 있어서,
            // 그 뒤로 메인메뉴를 전혀 거치지 않고 그냥 테스트 씬을 다시 만들어
            // Play만 눌러도 매번 예전 세이브를 자동으로 덮어써버리는 문제가 있었음
            // (사용자 재현: "setup test scene을 해도 이전에 저장했던 내용이
            // 남아있어"). 이어하기는 "1회성" 동작이어야 하므로, 로드가 끝나면
            // 곧바로 새 게임 상태로 되돌려 이 플래그를 소비(consume)한다.
            PlayerPrefs.SetInt("IsNewGame", 1);
            PlayerPrefs.Save();
        }
    }

    public void SaveGame()
    {
        GameData data = new GameData();

        // 1. 플레이어 위치 저장
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) player = pc.gameObject;
        }

        if (player != null)
        {
            data.playerPosition[0] = player.transform.position.x;
            data.playerPosition[1] = player.transform.position.y;
            data.playerPosition[2] = player.transform.position.z;
        }
        else
        {
            Debug.LogWarning("SaveGame: 플레이어를 찾을 수 없습니다.");
        }

        // 2. 시간 저장
        if (TimeManager.Instance != null)
        {
            data.year = TimeManager.Instance.Year;
            data.month = TimeManager.Instance.Month;
            data.day = TimeManager.Instance.Day;
            data.hour = TimeManager.Instance.Hour;
            data.minute = TimeManager.Instance.Minute;
        }
        else
        {
            Debug.LogWarning("SaveGame: TimeManager를 찾을 수 없습니다.");
        }

        // 3. 인벤토리 저장
        if (InventoryManager.Instance != null)
        {
            if (InventoryManager.Instance.slots != null)
            {
                foreach (var slot in InventoryManager.Instance.slots)
                {
                    if (slot.item != null)
                    {
                        data.inventoryData.Add(new SavedSlot { itemName = slot.item.name, amount = slot.count });
                    }
                    else
                    {
                        data.inventoryData.Add(new SavedSlot { itemName = "", amount = 0 });
                    }
                }
            }

            if (InventoryManager.Instance.quickbarItems != null)
            {
                foreach (var quickItem in InventoryManager.Instance.quickbarItems)
                {
                    if (quickItem != null)
                    {
                        data.quickbarData.Add(quickItem.name);
                    }
                    else
                    {
                        data.quickbarData.Add("");
                    }
                }
            }
        }

        // 4. 밭(작물) 저장
        CropNode[] cropNodes = FindObjectsByType<CropNode>(FindObjectsInactive.Include);
        foreach (var node in cropNodes)
        {
            if (node.SeedData != null)
            {
                SavedCrop cropData = new SavedCrop();
                cropData.position = new float[3] { node.transform.position.x, node.transform.position.y, node.transform.position.z };
                cropData.cropName = node.SeedData.name;
                cropData.remainingHours = node.HoursGrown;
                data.fieldData.Add(cropData);
            }
        }

        // 5. 경작된 땅(빈 밭 포함) 저장
        if (FarmingManager.Instance != null)
        {
            List<Vector3Int> tilledPos = FarmingManager.Instance.GetAllTilledPositions();
            foreach (var pos in tilledPos)
            {
                data.tilledDirtData.Add(new SavedTile { x = pos.x, y = pos.y, z = pos.z });
            }
        }

        // 6. JSON 변환 및 저장
        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(SavePath, json);
        Debug.Log($"저장 완료: {SavePath}");
    }

    public void LoadGame()
    {
        Debug.Log("[DIAG] LoadGame() 진입");
        if (!File.Exists(SavePath))
        {
            Debug.LogWarning("LoadGame: 저장된 파일이 없습니다.");
            return;
        }

        string json = File.ReadAllText(SavePath);
        GameData data = JsonUtility.FromJson<GameData>(json);
        if (data == null)
        {
            Debug.LogError("LoadGame: 데이터 파싱 실패");
            return;
        }
        Debug.Log($"[DIAG] LoadGame() JSON 파싱 완료. inventoryData={data.inventoryData?.Count}, fieldData={data.fieldData?.Count}, tilledDirtData={data.tilledDirtData?.Count}");

        // 1. 플레이어 위치 적용
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) player = pc.gameObject;
        }

        if (player != null)
        {
            player.transform.position = new Vector3(data.playerPosition[0], data.playerPosition[1], data.playerPosition[2]);
        }

        // 2. 시간 적용
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.Year = data.year;
            TimeManager.Instance.Month = data.month;
            TimeManager.Instance.Day = data.day;
            TimeManager.Instance.Hour = data.hour;
            TimeManager.Instance.Minute = data.minute;
            
            // UI 강제 업데이트를 위해 이벤트 수동 호출을 지원한다면 여기서 호출하거나,
            // 시간이 1초(게임내 1분) 흐르면 자동으로 UI가 갱신됩니다.
        }

        // 3. 인벤토리 적용
        if (InventoryManager.Instance != null && data.inventoryData != null)
        {
            for (int i = 0; i < data.inventoryData.Count; i++)
            {
                if (i >= InventoryManager.Instance.slots.Length) break;

                SavedSlot savedSlot = data.inventoryData[i];
                if (!string.IsNullOrEmpty(savedSlot.itemName))
                {
                    ItemData item = Resources.Load<ItemData>("Items/" + savedSlot.itemName);
                    InventoryManager.Instance.slots[i].item = item;
                    InventoryManager.Instance.slots[i].count = savedSlot.amount;
                }
                else
                {
                    InventoryManager.Instance.slots[i].item = null;
                    InventoryManager.Instance.slots[i].count = 0;
                }
            }

            if (data.quickbarData != null)
            {
                for (int i = 0; i < data.quickbarData.Count; i++)
                {
                    if (i >= InventoryManager.Instance.quickbarItems.Length) break;

                    string qItemName = data.quickbarData[i];
                    if (!string.IsNullOrEmpty(qItemName))
                    {
                        ItemData item = Resources.Load<ItemData>("Items/" + qItemName);
                        InventoryManager.Instance.quickbarItems[i] = item;
                    }
                    else
                    {
                        InventoryManager.Instance.quickbarItems[i] = null;
                    }
                }
            }
            
            InventoryManager.Instance.NotifyInventoryChanged();
        }

        // 4. 경작된 땅 복구
        Debug.Log("[DIAG] 4. 경작된 땅 복구 시작");
        if (FarmingManager.Instance != null && data.tilledDirtData != null)
        {
            List<Vector3Int> tilledPos = new List<Vector3Int>();
            foreach (var savedTile in data.tilledDirtData)
            {
                tilledPos.Add(new Vector3Int(savedTile.x, savedTile.y, savedTile.z));
            }
            FarmingManager.Instance.RestoreTilledDirt(tilledPos);
        }
        Debug.Log("[DIAG] 4. 경작된 땅 복구 완료");

        // 5. 밭(작물) 적용
        Debug.Log($"[DIAG] 5. 작물 적용 시작 (FarmingManager.Instance null: {FarmingManager.Instance == null})");
        if (data.fieldData != null && FarmingManager.Instance != null)
        {
            FarmingManager.Instance.ClearAllCrops();
            Debug.Log("[DIAG] ClearAllCrops() 완료, foreach 시작");

            foreach (var savedCrop in data.fieldData)
            {
                Vector3 savedPos = new Vector3(savedCrop.position[0], savedCrop.position[1], savedCrop.position[2]);
                Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(savedPos);

                ItemData seedItem = Resources.Load<ItemData>("Items/" + savedCrop.cropName);
                if (seedItem != null)
                {
                    // 땅이 경작되지 않았다면 강제로 경작
                    if (!FarmingManager.Instance.IsTilled(cellPos))
                    {
                        FarmingManager.Instance.TryTill(cellPos);
                    }
                    
                    // 작물 심기
                    // [Fix #5] 이전에는 PlantSeed()가 아무것도 반환하지 않아서 방금 생성한
                    // 노드를 다시 FindObjectsByType<CropNode>()로 셀 좌표 매칭해 찾아야
                    // 했음. ClearAllCrops()의 Destroy()는 이번 프레임이 끝나야 실제로
                    // 적용되므로, 같은 프레임에 검색하면 파괴 예정인 "옛" 노드가 같은
                    // 셀 좌표로 먼저 걸려 RestoreState()가 잘못된 노드에 적용될 수 있었음.
                    // PlantSeed()가 직접 반환하는 새 노드를 바로 사용하도록 수정.
                    CropNode plantedNode = FarmingManager.Instance.PlantSeed(cellPos, seedItem);
                    if (plantedNode != null)
                    {
                        plantedNode.RestoreState(savedCrop.remainingHours);
                    }
                }
            }
        }

        Debug.Log("[DIAG] 5. 작물 적용 완료");
        Debug.Log("불러오기 완료");
    }
}
