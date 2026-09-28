using UnityEngine;

/// <summary>
/// 아이템 분류를 위한 열거형
/// </summary>
public enum ItemType
{
    Crop,       // 수확된 작물
    Seed,       // 씨앗
    Beverage,   // 음료 / 양조 결과물
    Material,   // 가공 재료
    Tool        // 도구
}

/// <summary>
/// 작물 성장 속도 분류. 인게임 시간 기준 프리셋(빠름 6h / 보통 12h / 느림 24h)에 대응합니다.
/// </summary>
public enum CropGrowthSpeed
{
    Fast,   // 빠른 작물
    Normal, // 보통 작물
    Slow    // 느린 작물
}

/// <summary>
/// 개별 아이템의 기본 데이터를 정의하는 ScriptableObject입니다.
/// Unity 에디터에서 Assets > Create > Farmtender > Item 으로 생성할 수 있습니다.
/// </summary>
[CreateAssetMenu(fileName = "NewItem", menuName = "Farmtender/Item")]
public class ItemData : ScriptableObject
{
    [Header("Identification")]
    [Tooltip("아이템 고유 식별자 (예: crop_strawberry, seed_potato)")]
    public string itemID;

    [Tooltip("게임 내 표시될 아이템 이름")]
    public string itemName;

    [Tooltip("인벤토리 및 UI에 표시될 아이콘")]
    public Sprite icon;

    [Header("Classification")]
    [Tooltip("아이템 분류 타입")]
    public ItemType itemType;

    [Header("Stacking")]
    [Tooltip("한 슬롯에 쌓을 수 있는 최대 수량")]
    public int maxStack = 99;

    [Header("Economy")]
    [Tooltip("상점에서 구매할 때의 가격")]
    public int buyPrice;

    [Tooltip("상점에 판매할 때의 가격")]
    public int sellPrice;

    [Header("Info")]
    [Tooltip("아이템 설명 텍스트")]
    [TextArea(2, 4)]
    public string description;

    [Header("Farming")]
    [Tooltip("이 아이템을 밭에 심을 수 있는지 여부 (수확한 작물 자체를 심는 방식)")]
    [UnityEngine.Serialization.FormerlySerializedAs("isSeed")]
    public bool isPlantable;

    [Tooltip("심었을 때 다 자라면 수확할 작물 아이템 (보통 자기 자신)")]
    public ItemData resultCrop;

    public const int FastGrowthHours = 6;
    public const int NormalGrowthHours = 12;
    public const int SlowGrowthHours = 24;

    [Tooltip("성장 속도 분류 (빠름 6h / 보통 12h / 느림 24h)")]
    public CropGrowthSpeed growthSpeed = CropGrowthSpeed.Normal;

    [Tooltip("0보다 크면 분류 프리셋 대신 이 값(인게임 시간)을 사용합니다.")]
    public int hoursToGrow;

    [Tooltip("수확 시 최소 획득 수량")]
    [Min(1)] public int minHarvestAmount = 1;

    [Tooltip("수확 시 최대 획득 수량 (최소값 이상, 이 값도 포함)")]
    [Min(1)] public int maxHarvestAmount = 1;

    /// <summary>수확 시 획득할 수량을 min~max(포함) 범위에서 무작위로 결정</summary>
    public int RollHarvestAmount()
    {
        int min = Mathf.Max(1, minHarvestAmount);
        int max = Mathf.Max(min, maxHarvestAmount);
        return Random.Range(min, max + 1);
    }

    /// <summary>실제 적용되는 성장 시간(인게임 시간 단위)</summary>
    public int GrowthHours
    {
        get
        {
            if (hoursToGrow > 0) return hoursToGrow;
            switch (growthSpeed)
            {
                case CropGrowthSpeed.Fast: return FastGrowthHours;
                case CropGrowthSpeed.Slow: return SlowGrowthHours;
                default: return NormalGrowthHours;
            }
        }
    }
}
