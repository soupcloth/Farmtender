using UnityEngine;

/// <summary>
/// 테스트 환경에서 게임 시작 시 인벤토리에 초기 아이템을 주입하는 임시 스크립트입니다.
/// </summary>
public class TestInventoryInjector : MonoBehaviour
{
    public ItemData slot1Item;
    public int slot1Count = 10;
    
    public ItemData slot2Item;
    public int slot2Count = 10;

    [Header("Extra test items (e.g. brewing ingredients)")]
    public ItemData[] extraItems;
    public int extraItemCount = 10;

    private void Start()
    {
        // "이어하기"로 들어왔을 때는 넣지 않는다. 저장된 인벤토리를 불러온 위에 테스트 아이템이 더해지면 안 된다.
        // (새 게임일 때만 초기 재료를 준다)
        if (SaveManager.IsContinueEntry)
        {
            Destroy(this);
            return;
        }

        if (InventoryManager.Instance != null)
        {
            if (slot1Item != null) InventoryManager.Instance.AddItem(slot1Item, slot1Count);
            if (slot2Item != null) InventoryManager.Instance.AddItem(slot2Item, slot2Count);

            if (extraItems != null)
            {
                foreach (ItemData extra in extraItems)
                    if (extra != null) InventoryManager.Instance.AddItem(extra, extraItemCount);
            }
        }
        
        // 주입 완료 후 스스로를 제거합니다.
        Destroy(this);
    }
}
