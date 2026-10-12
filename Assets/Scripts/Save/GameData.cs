using System;
using System.Collections.Generic;

// 저장 파일(JSON)의 모양. 예전 저장 파일에 없는 필드는 불러올 때 기본값(0, null, 빈 목록)이 된다.
// 아이템/레시피는 "고정 ID"와 "에셋 이름"을 둘 다 적어 두고, 불러올 때 ID를 먼저 찾고 없으면 이름으로 찾는다.

[Serializable]
public struct SavedSlot
{
    public string itemName; // 에셋 이름 (예전 저장 파일과의 호환용)
    public string itemId;   // ItemData.itemID (에셋 이름이 바뀌어도 찾을 수 있게)
    public int amount;
}

[Serializable]
public struct SavedCrop
{
    public float[] position;
    public string cropName;
    public string cropId;
    public int remainingHours; // 이름과 달리 "지금까지 자란 시간"이 들어 있다 (예전 저장 파일과의 호환 때문에 이름 유지)
    public int plantedMinute;  // 심은 순간의 '분' (성장 진행률 표시용)
}

[Serializable]
public struct SavedTile
{
    public int x;
    public int y;
    public int z;
}

[Serializable]
public struct SavedIngredient
{
    public string itemName;
    public string itemId;
    public int amount;
}

/// <summary>끓임 솥 하나의 저장 상태.</summary>
[Serializable]
public class SavedKettle
{
    public string id;         // 씬 오브젝트 이름 (Kettle_Left 등)
    public string state;      // KettleState 이름 (숫자가 아니라 이름으로 저장해서 단계가 추가돼도 어긋나지 않는다)
    public string recipeName; // 레시피 에셋 이름
    public string recipeId;   // BrewRecipe.recipeId
    public float remainingSeconds; // 예전(version 2) 저장 파일용. 지금은 finishMinute를 쓴다
    public double finishMinute;    // 끓이기가 끝나는 시각 (누적 게임 분)
    public List<SavedIngredient> loaded = new List<SavedIngredient>();
}

/// <summary>발효통 하나의 저장 상태.</summary>
[Serializable]
public class SavedTank
{
    public string id;         // FermentationTank.tankId (T01 등)
    public string state;      // TankState 이름
    public string recipeName;
    public string recipeId;
    public float remainingSeconds; // 예전(version 2) 저장 파일용
    public double finishMinute;    // 발효가 끝나는 시각 (누적 게임 분)
    public int poursLeft;          // 앞으로 술을 뽑을 수 있는 횟수 (version 6부터. 없으면 가득 찬 것으로 본다)
    public int barSlot = -1;       // 바 선반에 올라가 있으면 자리 번호(0 = 맨 오른쪽), 지하 제자리에 있으면 -1 (version 5부터)
}

[Serializable]
public class GameData
{
    // 저장 형식 버전. 0 = 버전 표시가 없던 예전 파일(양조/카메라 정보 없음), 2 = 양조/카메라/ID 포함,
    // 3 = 양조 타이머를 "끝나는 게임 시각"으로 저장 (elapsedGameMinutes, finishMinute),
    // 5 = 발효통이 바 선반에 올라가 있는지 포함 (SavedTank.barSlot),
    // 6 = 발효통에서 술을 뽑을 수 있는 남은 횟수 포함 (SavedTank.poursLeft),
    // 7 = 잔고 포함 (money).
    public int version;

    // 잔고 (version 7부터. 없는 파일을 불러오면 지금 잔고를 그대로 둔다)
    public int money;

    // 누적 게임 시간(분). 양조 타이머의 기준 시계 (TimeManager.ElapsedGameMinutes)
    public double elapsedGameMinutes;

    public float[] playerPosition = new float[3];
    public int year;
    public int month;
    public int day;
    public int hour;
    public int minute;

    // 카메라 상태 (실내에서 저장했을 때 실내 화면 범위/줌을 되살리기 위해)
    public bool hasCameraState;
    public bool cameraUseBounds;
    public float cameraMinX;
    public float cameraMinY;
    public float cameraMaxX;
    public float cameraMaxY;
    public float cameraZoom; // 0이면 야외 기본 줌

    public List<SavedSlot> inventoryData = new List<SavedSlot>();
    public List<string> quickbarData = new List<string>(); // 에셋 이름
    public List<string> quickbarIds = new List<string>();  // ItemData.itemID (quickbarData와 같은 순서)
    public List<SavedCrop> fieldData = new List<SavedCrop>();
    public List<SavedTile> tilledDirtData = new List<SavedTile>();

    // 양조장
    public List<SavedKettle> kettleData = new List<SavedKettle>();
    public List<SavedTank> tankData = new List<SavedTank>();
}
