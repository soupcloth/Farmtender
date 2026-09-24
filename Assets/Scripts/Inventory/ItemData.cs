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
    [Tooltip("이 아이템이 씨앗인지 여부")]
    public bool isSeed;

    [Tooltip("씨앗일 경우 다 자랐을 때 수확할 작물 아이템")]
    public ItemData resultCrop;

    [Tooltip("씨앗이 다 자라기까지 필요한 일(Days) 수")]
    public int daysToGrow;
}
