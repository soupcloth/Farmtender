using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 저장/불러오기. 플레이어 위치, 시간, 인벤토리, 밭, 양조장(솥/발효통), 카메라 범위를 한 파일(JSON)에 담는다.
///  - 저장: 임시 파일에 먼저 쓴 뒤 교체하고, 이전 파일은 백업(.bak)으로 남긴다. 쓰다가 중단돼도 이전 저장이 망가지지 않는다.
///  - 불러오기: 파일 전체를 먼저 읽어 검사한 뒤에만 게임에 적용한다. 본 파일이 망가졌으면 백업으로 시도한다.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    /// <summary>저장 형식 버전 (GameData.version 참고).</summary>
    public const int CurrentVersion = 7;

    // [Fix #1] MainMenuController가 저장 파일 존재 여부를 확인할 때도 같은 경로를 쓰도록
    // static 프로퍼티로 노출 (기존에는 MainMenuController가 "GameData.json"이라는
    // 다른 파일명을 하드코딩해서 실제 저장 파일(SaveData.json)과 어긋나 있었음).
    public static string SaveFilePath => Application.persistentDataPath + "/SaveData.json";
    private static string BackupFilePath => SaveFilePath + ".bak";
    private static string TempFilePath => SaveFilePath + ".tmp";

    private string SavePath => SaveFilePath;

    /// <summary>이번에 게임 씬에 들어올 때 "이어하기"로 저장을 불러왔는지.</summary>
    public static bool LoadedOnSceneEntry { get; private set; }

    /// <summary>
    /// 지금 씬 진입이 "이어하기"인지. 테스트 아이템 주입기처럼 새 게임에서만 동작해야 하는 코드가 확인한다.
    /// (이미 불러왔거나, 아직 불러오기 전이지만 이어하기 표시가 남아 있는 경우 모두 true)
    /// </summary>
    public static bool IsContinueEntry => LoadedOnSceneEntry || PlayerPrefs.GetInt("IsNewGame", 1) == 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadedOnSceneEntry = false;

        // [Fix #1] "이어하기" 버튼을 누르면 MainMenuController가 PlayerPrefs["IsNewGame"]=0을
        // 저장하고 게임 씬을 로드한다. SaveManager는 DontDestroyOnLoad라서 Start()는 한 번만
        // 실행되므로, 게임 씬이 로드될 때마다(재진입 포함) 검사하도록 sceneLoaded 이벤트를 쓴다.
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        LoadedOnSceneEntry = false;

        // 메인메뉴 씬 자체로 돌아온 것은 "게임 씬 진입"이 아니므로 무시.
        if (scene.name == "MainMenuScene") return;
        CheckAndAutoLoad();
    }

    // 에디터에서 MainMenuScene을 거치지 않고 게임 씬을 바로 Play하는 경우, sceneLoaded가
    // "맨 처음 활성화된 씬"에 대해서는 호출되지 않는 경우가 있어 Start()에서도 한 번 더 검사한다.
    // 이어하기 표시는 한 번 불러오면 지워지므로 두 번 불러오지는 않는다.
    private void Start()
    {
        CheckAndAutoLoad();
    }

    private void CheckAndAutoLoad()
    {
        bool isNewGame = PlayerPrefs.GetInt("IsNewGame", 1) == 1;
        if (!isNewGame)
        {
            LoadedOnSceneEntry = LoadGame();

            // [Fix] PlayerPrefs는 에디터를 재시작해도, 씬을 다시 만들어도 남아 있는 값이다.
            // "이어하기"는 1회성 동작이어야 하므로, 불러오기가 끝나면 곧바로 새 게임 상태로 되돌려
            // 이 표시를 소비(consume)한다.
            PlayerPrefs.SetInt("IsNewGame", 1);
            PlayerPrefs.Save();
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  저장
    // ═══════════════════════════════════════════════════════════

    /// <summary>현재 상태를 저장한다. 성공하면 true. 실패해도 이전 저장 파일은 그대로 남는다.</summary>
    public bool SaveGame()
    {
        try
        {
            GameData data = CaptureGameData();
            string json = JsonUtility.ToJson(data, true);
            WriteSaveFile(json);
            Debug.Log($"저장 완료: {SavePath}");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"SaveGame: 저장에 실패했습니다. 이전 저장 파일은 그대로 둡니다. ({e.Message})");
            return false;
        }
    }

    // 임시 파일에 먼저 다 쓴 다음 본 파일과 바꾼다. 이전 본 파일은 백업으로 남긴다.
    private void WriteSaveFile(string json)
    {
        string temp = TempFilePath;
        string backup = BackupFilePath;
        File.WriteAllText(temp, json);

        if (File.Exists(SavePath))
        {
            try
            {
                File.Replace(temp, SavePath, backup);
                return;
            }
            catch (Exception)
            {
                // 일부 플랫폼/파일 시스템은 Replace를 지원하지 않는다. 아래의 "백업 복사 → 교체"로 처리한다.
            }

            File.Copy(SavePath, backup, true);
            File.Delete(SavePath);
        }

        File.Move(temp, SavePath);
    }

    private GameData CaptureGameData()
    {
        GameData data = new GameData();
        data.version = CurrentVersion;

        // 1. 플레이어 위치
        GameObject player = FindPlayer();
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

        // 1-1. 카메라 범위/줌 (실내에서 저장했을 때 실내 화면을 되살리기 위해)
        CameraController cam = FindCameraController();
        if (cam != null)
        {
            data.hasCameraState = true;
            data.cameraUseBounds = cam.useMapBounds;
            data.cameraMinX = cam.boundsMin.x;
            data.cameraMinY = cam.boundsMin.y;
            data.cameraMaxX = cam.boundsMax.x;
            data.cameraMaxY = cam.boundsMax.y;
            data.cameraZoom = cam.HasCustomZoom ? cam.TargetZoom : 0f;
        }

        // 2. 시간
        if (TimeManager.Instance != null)
        {
            data.year = TimeManager.Instance.Year;
            data.month = TimeManager.Instance.Month;
            data.day = TimeManager.Instance.Day;
            data.hour = TimeManager.Instance.Hour;
            data.minute = TimeManager.Instance.Minute;
            data.elapsedGameMinutes = TimeManager.Instance.ElapsedGameMinutes;
        }
        else
        {
            Debug.LogWarning("SaveGame: TimeManager를 찾을 수 없습니다.");
        }

        // 2-1. 잔고
        if (MoneyManager.Instance != null) data.money = MoneyManager.Instance.Balance;

        // 3. 인벤토리
        if (InventoryManager.Instance != null)
        {
            if (InventoryManager.Instance.slots != null)
            {
                foreach (SlotData slot in InventoryManager.Instance.slots)
                {
                    if (slot != null && !slot.IsEmpty)
                        data.inventoryData.Add(new SavedSlot { itemName = slot.item.name, itemId = slot.item.itemID, amount = slot.count });
                    else
                        data.inventoryData.Add(new SavedSlot { itemName = "", itemId = "", amount = 0 });
                }
            }

            if (InventoryManager.Instance.quickbarItems != null)
            {
                foreach (ItemData quickItem in InventoryManager.Instance.quickbarItems)
                {
                    data.quickbarData.Add(quickItem != null ? quickItem.name : "");
                    data.quickbarIds.Add(quickItem != null ? quickItem.itemID ?? "" : "");
                }
            }
        }

        // 4. 밭(작물)
        CropNode[] cropNodes = FindObjectsByType<CropNode>(FindObjectsInactive.Include);
        foreach (CropNode node in cropNodes)
        {
            if (node.SeedData == null) continue;

            SavedCrop cropData = new SavedCrop();
            cropData.position = new float[3] { node.transform.position.x, node.transform.position.y, node.transform.position.z };
            cropData.cropName = node.SeedData.name;
            cropData.cropId = node.SeedData.itemID;
            cropData.remainingHours = node.HoursGrown;
            cropData.plantedMinute = node.PlantedMinute;
            data.fieldData.Add(cropData);
        }

        // 5. 경작된 땅(빈 밭 포함)
        if (FarmingManager.Instance != null)
        {
            List<Vector3Int> tilledPos = FarmingManager.Instance.GetAllTilledPositions();
            foreach (Vector3Int pos in tilledPos)
            {
                data.tilledDirtData.Add(new SavedTile { x = pos.x, y = pos.y, z = pos.z });
            }
        }

        // 6. 양조장: 솥과 발효통의 진행 상태.
        //    이송 중인 원액은 아직 솥에 있는 것으로 저장한다 (BoilKettle.SaveState / FermentationTank.SaveState).
        foreach (BoilKettle kettle in FindObjectsByType<BoilKettle>(FindObjectsInactive.Include))
        {
            SavedKettle saved = new SavedKettle();
            saved.id = kettle.SaveId;
            saved.state = kettle.SaveState.ToString();
            saved.recipeName = kettle.Recipe != null ? kettle.Recipe.name : "";
            saved.recipeId = kettle.Recipe != null ? kettle.Recipe.recipeId ?? "" : "";
            saved.finishMinute = kettle.FinishMinute;
            foreach (KeyValuePair<ItemData, int> pair in kettle.GetLoadedItems())
            {
                saved.loaded.Add(new SavedIngredient { itemName = pair.Key.name, itemId = pair.Key.itemID, amount = pair.Value });
            }
            data.kettleData.Add(saved);
        }

        foreach (FermentationTank tank in FindObjectsByType<FermentationTank>(FindObjectsInactive.Include))
        {
            BrewRecipe recipe = tank.Wort != null ? tank.Wort.recipe : null;
            SavedTank saved = new SavedTank();
            saved.id = tank.tankId;
            saved.state = tank.SaveState.ToString();
            saved.recipeName = recipe != null ? recipe.name : "";
            saved.recipeId = recipe != null ? recipe.recipeId ?? "" : "";
            saved.finishMinute = tank.FinishMinute;
            saved.poursLeft = tank.PoursLeft;
            // 선반에 놓여 있는 통만 자리 번호를 적는다. 옮겨지는 중인 통은 지하 제자리에 있는 것으로 저장된다.
            saved.barSlot = tank.Place == TankPlace.Bar ? tank.BarSlot : -1;
            data.tankData.Add(saved);
        }

        return data;
    }

    // ═══════════════════════════════════════════════════════════
    //  불러오기
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// 저장 파일을 불러와 게임에 적용한다. 성공하면 true.
    /// 파일이 없거나 망가졌으면 게임 상태를 건드리지 않고 false를 돌려준다.
    /// </summary>
    public bool LoadGame()
    {
        if (!File.Exists(SavePath) && !File.Exists(BackupFilePath))
        {
            Debug.LogWarning("LoadGame: 저장된 파일이 없습니다.");
            return false;
        }

        GameData data = ReadSaveFile(SavePath);
        if (data == null)
        {
            data = ReadSaveFile(BackupFilePath);
            if (data != null) Debug.LogWarning("LoadGame: 저장 파일을 읽을 수 없어 백업 파일로 불러옵니다.");
        }
        if (data == null)
        {
            Debug.LogError("LoadGame: 저장 파일을 읽을 수 없습니다. 게임 상태는 바꾸지 않습니다.");
            return false;
        }

        try
        {
            ApplyGameData(data);
        }
        catch (Exception e)
        {
            Debug.LogError($"LoadGame: 적용 중 오류가 발생했습니다. ({e})");
            return false;
        }

        Debug.Log("불러오기 완료");
        return true;
    }

    // 파일을 읽고 형식을 검사한다. 쓸 수 없는 파일이면 null. (게임 상태는 건드리지 않는다)
    private static GameData ReadSaveFile(string path)
    {
        if (!File.Exists(path)) return null;

        GameData data;
        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return null;
            data = JsonUtility.FromJson<GameData>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"LoadGame: {path} 읽기 실패 ({e.Message})");
            return null;
        }

        if (data == null) return null;

        // 플레이어 위치는 반드시 숫자 3개여야 한다
        if (data.playerPosition == null || data.playerPosition.Length < 3) return null;
        for (int i = 0; i < 3; i++)
        {
            if (float.IsNaN(data.playerPosition[i]) || float.IsInfinity(data.playerPosition[i])) return null;
        }

        // 목록이 빠져 있으면 빈 목록으로 채워서 뒤에서 null 검사를 반복하지 않게 한다
        if (data.inventoryData == null) data.inventoryData = new List<SavedSlot>();
        if (data.quickbarData == null) data.quickbarData = new List<string>();
        if (data.quickbarIds == null) data.quickbarIds = new List<string>();
        if (data.fieldData == null) data.fieldData = new List<SavedCrop>();
        if (data.tilledDirtData == null) data.tilledDirtData = new List<SavedTile>();
        if (data.kettleData == null) data.kettleData = new List<SavedKettle>();
        if (data.tankData == null) data.tankData = new List<SavedTank>();

        // 위치가 잘못된 작물 기록은 미리 걸러낸다
        data.fieldData.RemoveAll(crop => crop.position == null || crop.position.Length < 3);

        return data;
    }

    private void ApplyGameData(GameData data)
    {
        // 아이템/레시피 찾기표 (ID 우선, 없으면 에셋 이름)
        Dictionary<string, ItemData> itemsById = new Dictionary<string, ItemData>();
        Dictionary<string, ItemData> itemsByName = new Dictionary<string, ItemData>();
        foreach (ItemData item in Resources.LoadAll<ItemData>("Items"))
        {
            if (item == null) continue;
            itemsByName[item.name] = item;
            if (!string.IsNullOrEmpty(item.itemID)) itemsById[item.itemID] = item;
        }

        ItemData FindItem(string id, string assetName)
        {
            if (!string.IsNullOrEmpty(id) && itemsById.TryGetValue(id, out ItemData byId)) return byId;
            if (!string.IsNullOrEmpty(assetName) && itemsByName.TryGetValue(assetName, out ItemData byName)) return byName;
            if (!string.IsNullOrEmpty(id) || !string.IsNullOrEmpty(assetName))
                Debug.LogWarning($"LoadGame: 아이템을 찾을 수 없습니다 (id='{id}', name='{assetName}'). 이 항목은 건너뜁니다.");
            return null;
        }

        // 0. 불러오기 전에 진행 중이던 임시 상태를 정리한다
        if (BrewingUIManager.Instance != null && BrewingUIManager.IsOpen) BrewingUIManager.Instance.Close();
        if (TabletUI.Instance != null) TabletUI.Instance.Close();
        if (TransferMachine.Instance != null) TransferMachine.Instance.CancelAllTransfers();
        if (KegDeliverySystem.Instance != null) KegDeliverySystem.Instance.CancelDelivery();

        GameObject player = FindPlayer();
        if (player != null)
        {
            // 운전 중이면 먼저 내린다 (차량을 따라가는 처리가 불러온 위치를 덮어쓰지 않게)
            PlayerCarDriver driver = player.GetComponent<PlayerCarDriver>();
            if (driver != null) driver.ExitForLoad();

            // 1. 플레이어 위치
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            player.transform.position = new Vector3(data.playerPosition[0], data.playerPosition[1], data.playerPosition[2]);
        }

        // 1-1. 카메라: 저장 당시의 화면 범위/줌을 되살리고 플레이어 위치로 바로 옮긴다
        CameraController cam = FindCameraController();
        if (cam != null)
        {
            if (data.hasCameraState)
            {
                if (data.cameraUseBounds)
                    cam.SetBounds(new Vector2(data.cameraMinX, data.cameraMinY), new Vector2(data.cameraMaxX, data.cameraMaxY));
                else
                    cam.ClearBounds();

                if (data.cameraZoom > 0f) cam.SetZoom(data.cameraZoom);
                else cam.ResetZoom();
                cam.SnapZoom();
            }
            cam.SnapToTarget();
        }

        // 2. 시간 (시계 화면도 바로 갱신된다)
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.SetTime(data.year, data.month, data.day, data.hour, data.minute);
            // 양조 타이머의 기준 시계도 저장 시점으로 되돌린다 (끝나는 시각과 같은 기준이어야 한다)
            if (data.version >= 3) TimeManager.Instance.SetElapsedGameMinutes(data.elapsedGameMinutes);
        }

        // 2-1. 잔고 (잔고가 없던 예전 저장 파일은 지금 값을 그대로 둔다)
        if (MoneyManager.Instance != null && data.version >= 7) MoneyManager.Instance.SetBalance(data.money);

        // 3. 인벤토리: 전부 비운 뒤 저장된 내용으로 채운다
        if (InventoryManager.Instance != null)
        {
            InventoryManager inventory = InventoryManager.Instance;

            for (int i = 0; i < inventory.slots.Length; i++)
            {
                inventory.slots[i].Clear();
                if (i >= data.inventoryData.Count) continue;

                SavedSlot savedSlot = data.inventoryData[i];
                if (savedSlot.amount <= 0) continue;
                if (string.IsNullOrEmpty(savedSlot.itemName) && string.IsNullOrEmpty(savedSlot.itemId)) continue;

                ItemData item = FindItem(savedSlot.itemId, savedSlot.itemName);
                if (item == null) continue; // 찾지 못한 아이템은 빈 칸으로 둔다 (아이템 없는 칸에 수량만 남지 않게)

                inventory.slots[i].item = item;
                inventory.slots[i].count = savedSlot.amount;
            }

            for (int i = 0; i < inventory.quickbarItems.Length; i++)
            {
                string quickName = i < data.quickbarData.Count ? data.quickbarData[i] : null;
                string quickId = i < data.quickbarIds.Count ? data.quickbarIds[i] : null;
                bool hasEntry = !string.IsNullOrEmpty(quickName) || !string.IsNullOrEmpty(quickId);
                inventory.quickbarItems[i] = hasEntry ? FindItem(quickId, quickName) : null;
            }

            inventory.NotifyInventoryChanged();
        }

        // 4. 경작된 땅 복구
        if (FarmingManager.Instance != null)
        {
            List<Vector3Int> tilledPos = new List<Vector3Int>();
            foreach (SavedTile savedTile in data.tilledDirtData)
            {
                tilledPos.Add(new Vector3Int(savedTile.x, savedTile.y, savedTile.z));
            }
            FarmingManager.Instance.RestoreTilledDirt(tilledPos);

            // 5. 밭(작물)
            FarmingManager.Instance.ClearAllCrops();

            foreach (SavedCrop savedCrop in data.fieldData)
            {
                ItemData seedItem = FindItem(savedCrop.cropId, savedCrop.cropName);
                if (seedItem == null) continue;

                Vector3 savedPos = new Vector3(savedCrop.position[0], savedCrop.position[1], savedCrop.position[2]);
                Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(savedPos);

                // 땅이 경작되지 않았다면 강제로 경작
                if (!FarmingManager.Instance.IsTilled(cellPos))
                {
                    FarmingManager.Instance.TryTill(cellPos);
                }

                // [Fix #5] PlantSeed()가 돌려주는 새 노드를 바로 쓴다. (ClearAllCrops()의 Destroy()는
                // 이번 프레임이 끝나야 적용되므로, 다시 검색하면 파괴 예정인 옛 노드가 걸릴 수 있다)
                CropNode plantedNode = FarmingManager.Instance.PlantSeed(cellPos, seedItem);
                if (plantedNode != null)
                {
                    plantedNode.RestoreState(savedCrop.remainingHours, savedCrop.plantedMinute);
                }
            }
        }

        // 6. 양조장. 양조 정보가 없는 예전 저장 파일(version 2 미만)은 솥/발효통을 건드리지 않는다.
        if (data.version >= 2)
        {
            RestoreBrewery(data, FindItem);
        }
    }

    private static void RestoreBrewery(GameData data, Func<string, string, ItemData> findItem)
    {
        BrewRecipe[] recipes = BrewRecipe.LoadAll();

        BrewRecipe FindRecipe(string id, string assetName)
        {
            if (!string.IsNullOrEmpty(id))
            {
                foreach (BrewRecipe r in recipes)
                    if (r != null && r.recipeId == id) return r;
            }
            if (!string.IsNullOrEmpty(assetName))
            {
                foreach (BrewRecipe r in recipes)
                    if (r != null && r.name == assetName) return r;
            }
            if (!string.IsNullOrEmpty(id) || !string.IsNullOrEmpty(assetName))
                Debug.LogWarning($"LoadGame: 레시피를 찾을 수 없습니다 (id='{id}', name='{assetName}'). 해당 설비는 비웁니다.");
            return null;
        }

        // 저장에 없는 솥/발효통은 빈 상태로 만든다 (인벤토리만 과거로 돌아가 재료가 복사되는 일을 막는다)
        foreach (BoilKettle kettle in FindObjectsByType<BoilKettle>(FindObjectsInactive.Include))
        {
            SavedKettle saved = data.kettleData.Find(k => k != null && k.id == kettle.SaveId);
            if (saved == null || !Enum.TryParse(saved.state, out KettleState state))
            {
                kettle.RestoreState(KettleState.Empty, null, null, 0f);
                continue;
            }

            List<KeyValuePair<ItemData, int>> loaded = new List<KeyValuePair<ItemData, int>>();
            if (saved.loaded != null)
            {
                foreach (SavedIngredient ingredient in saved.loaded)
                {
                    ItemData item = findItem(ingredient.itemId, ingredient.itemName);
                    if (item != null && ingredient.amount > 0)
                        loaded.Add(new KeyValuePair<ItemData, int>(item, ingredient.amount));
                }
            }

            BrewRecipe recipe = state == KettleState.Empty ? null : FindRecipe(saved.recipeId, saved.recipeName);
            kettle.RestoreState(state, recipe, loaded, FinishMinuteOf(data, saved.finishMinute, saved.remainingSeconds));
        }

        foreach (FermentationTank tank in FindObjectsByType<FermentationTank>(FindObjectsInactive.Include))
        {
            SavedTank saved = data.tankData.Find(t => t != null && t.id == tank.tankId);
            if (saved == null || !Enum.TryParse(saved.state, out TankState state))
            {
                tank.RestoreState(TankState.Empty, null, 0f);
                continue;
            }

            BrewRecipe recipe = state == TankState.Empty ? null : FindRecipe(saved.recipeId, saved.recipeName);
            tank.RestoreState(state, recipe, FinishMinuteOf(data, saved.finishMinute, saved.remainingSeconds),
                data.version >= 6 ? saved.poursLeft : 0);
        }

        // 바 선반: 선반에 올라가 있던 통을 다시 올려놓는다 (위치 정보가 없는 예전 파일은 전부 지하 제자리)
        BarKegShelf shelf = BarKegShelf.Instance;
        if (shelf != null)
        {
            shelf.ClearAll();
            if (data.version >= 5)
            {
                foreach (FermentationTank tank in FindObjectsByType<FermentationTank>(FindObjectsInactive.Include))
                {
                    SavedTank saved = data.tankData.Find(t => t != null && t.id == tank.tankId);
                    if (saved == null || saved.barSlot < 0) continue;
                    if (shelf.Place(saved.barSlot, tank)) tank.ArriveAtBar(saved.barSlot);
                }
            }
        }
    }

    // 끝나는 시각을 구한다. 예전(version 2) 파일은 "남은 초"만 있으므로 지금 시각에 더해서 만든다
    // (당시 현실 1초 = 게임 1분이었으므로 숫자를 그대로 분으로 쓴다).
    private static double FinishMinuteOf(GameData data, double finishMinute, float legacyRemainingSeconds)
    {
        if (data.version >= 3) return finishMinute;
        return BrewingUtil.NowMinutes + Mathf.Max(0f, legacyRemainingSeconds);
    }

    // ═══════════════════════════════════════════════════════════
    //  보조
    // ═══════════════════════════════════════════════════════════

    private static GameObject FindPlayer()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null) player = pc.gameObject;
        }
        return player;
    }

    private static CameraController FindCameraController()
    {
        return Camera.main != null ? Camera.main.GetComponent<CameraController>() : null;
    }
}
