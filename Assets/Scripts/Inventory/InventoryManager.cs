using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 인벤토리 한 칸의 데이터를 나타냅니다.
/// </summary>
[Serializable]
public class SlotData
{
    public ItemData item;
    public int count;

    public bool IsEmpty => item == null || count <= 0;

    public void Clear()
    {
        item = null;
        count = 0;
    }
}

/// <summary>
/// 플레이어 퀵바(5칸) 및 전체 인벤토리(총 25칸)를 관리하는 매니저입니다.
/// </summary>
public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Instance { get; private set; }

    public const int MaxSlots = 25;      // 총 슬롯 개수 25개
    public const int QuickBarSlots = 10; // 퀵바 개수 10개로 확장
    public SlotData[] slots = new SlotData[MaxSlots];
    
    // 하단 퀵바(0~9)가 어떤 '아이템'을 가리키는지 저장하는 배열 (RPG식 아이템 단축키)
    public ItemData[] quickbarItems = new ItemData[QuickBarSlots];

    public int SelectedSlotIndex { get; private set; } = 0;

    public event Action OnInventoryChanged;
    public event Action<int> OnSelectedSlotChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        // 슬롯 25개 초기화
        for (int i = 0; i < MaxSlots; i++)
        {
            slots[i] = new SlotData();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// [Fix - 메인메뉴 나가기 대응] InventoryManager는 DontDestroyOnLoad 싱글턴이라
    /// "메인메뉴로 나가기" 후 "새 게임"을 다시 눌러도 이전 플레이의 아이템이 그대로
    /// 남아있었다(오브젝트가 파괴되지 않아 Awake()가 다시 실행되지 않으므로). 진짜
    /// 새 게임을 시작할 때 MainMenuController가 이 메서드를 호출해 인벤토리/퀵바를
    /// 완전히 비운다.
    /// </summary>
    public void ResetInventory()
    {
        for (int i = 0; i < MaxSlots; i++)
        {
            slots[i].Clear();
        }
        for (int i = 0; i < QuickBarSlots; i++)
        {
            quickbarItems[i] = null;
        }
        SelectedSlotIndex = 0;
        NotifyInventoryChanged();
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;

        float scroll = Input.mouseScrollDelta.y;
        if (scroll != 0f)
        {
            ChangeSelectedSlot(scroll > 0f ? -1 : 1);
        }

        if (Input.GetKeyDown(KeyCode.Alpha1)) SetSelectedSlot(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SetSelectedSlot(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SetSelectedSlot(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) SetSelectedSlot(3);
        if (Input.GetKeyDown(KeyCode.Alpha5)) SetSelectedSlot(4);
        if (Input.GetKeyDown(KeyCode.Alpha6)) SetSelectedSlot(5);
        if (Input.GetKeyDown(KeyCode.Alpha7)) SetSelectedSlot(6);
        if (Input.GetKeyDown(KeyCode.Alpha8)) SetSelectedSlot(7);
        if (Input.GetKeyDown(KeyCode.Alpha9)) SetSelectedSlot(8);
        if (Input.GetKeyDown(KeyCode.Alpha0)) SetSelectedSlot(9);
    }

    public void NotifyInventoryChanged()
    {
        OnInventoryChanged?.Invoke();
    }

    /// <summary>
    /// 지정된 퀵바 인덱스에 현재 가방 칸에 있는 '아이템'을 단축키로 등록합니다.
    /// 이미 다른 퀵바에 같은 아이템이 있다면 기존 등록을 해제합니다.
    /// </summary>
    public void LinkQuickbarSlot(int quickbarIndex, int inventoryIndex)
    {
        if (quickbarIndex >= 0 && quickbarIndex < QuickBarSlots && inventoryIndex >= 0 && inventoryIndex < MaxSlots)
        {
            ItemData targetItem = slots[inventoryIndex].item;

            if (targetItem != null)
            {
                // 중복 검사: 다른 퀵바에 같은 아이템이 등록되어 있으면 해제
                for (int i = 0; i < QuickBarSlots; i++)
                {
                    if (i != quickbarIndex && quickbarItems[i] == targetItem)
                    {
                        quickbarItems[i] = null;
                    }
                }
            }

            // 선택한 퀵바 칸에 아이템 등록 (빈 칸을 선택했다면 null로 등록되어 해제됨)
            quickbarItems[quickbarIndex] = targetItem;
            NotifyInventoryChanged();
        }
    }

    /// <summary>
    /// 두 슬롯의 SlotData(아이템과 수량)를 완전히 맞바꾸고 이벤트를 호출합니다.
    /// </summary>
    public void SwapSlots(int indexA, int indexB)
    {
        if (indexA < 0 || indexA >= MaxSlots || indexB < 0 || indexB >= MaxSlots) return;
        if (indexA == indexB) return;

        ItemData tempItem = slots[indexA].item;
        int tempCount = slots[indexA].count;

        slots[indexA].item = slots[indexB].item;
        slots[indexA].count = slots[indexB].count;

        slots[indexB].item = tempItem;
        slots[indexB].count = tempCount;

        NotifyInventoryChanged();
    }

    /// <summary>
    /// 특정 인덱스의 슬롯을 선택합니다 (퀵바 0~4 범위 내).
    /// </summary>
    public void SetSelectedSlot(int index)
    {
        if (index >= 0 && index < QuickBarSlots && SelectedSlotIndex != index)
        {
            SelectedSlotIndex = index;
            OnSelectedSlotChanged?.Invoke(SelectedSlotIndex);
        }
    }

    /// <summary>
    /// 현재 선택된 슬롯에서 delta만큼 이동합니다 (퀵바 0~4 범위 내에서 순환).
    /// </summary>
    public void ChangeSelectedSlot(int delta)
    {
        int newIndex = SelectedSlotIndex + delta;
        if (newIndex < 0) newIndex = QuickBarSlots - 1;
        if (newIndex >= QuickBarSlots) newIndex = 0;
        SetSelectedSlot(newIndex);
    }

    public bool CanAddItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;
        int remaining = amount;
        for (int i = 0; i < MaxSlots && remaining > 0; i++)
        {
            if (slots[i].item == item && slots[i].count < item.maxStack)
                remaining -= (item.maxStack - slots[i].count);
        }
        if (remaining > 0)
        {
            int emptySlotsRequired = Mathf.CeilToInt((float)remaining / item.maxStack);
            int emptySlotCount = 0;
            for (int i = 0; i < MaxSlots; i++)
            {
                if (slots[i].IsEmpty) emptySlotCount++;
            }
            if (emptySlotCount < emptySlotsRequired) return false;
        }
        return true;
    }

    /// <summary>
    /// 여러 종류의 아이템이 "전부" 들어갈 수 있는지 검사한다.
    /// CanAddItem을 아이템마다 따로 부르면 같은 빈 칸을 여러 번 세게 되므로,
    /// 가상의 슬롯 복사본에 순서대로 넣어 보며 확인한다 (실제 인벤토리는 바뀌지 않는다).
    /// </summary>
    public bool CanAddItems(IReadOnlyList<KeyValuePair<ItemData, int>> items)
    {
        if (items == null) return true;

        ItemData[] simItems = new ItemData[MaxSlots];
        int[] simCounts = new int[MaxSlots];
        for (int i = 0; i < MaxSlots; i++)
        {
            if (slots[i].IsEmpty) continue;
            simItems[i] = slots[i].item;
            simCounts[i] = slots[i].count;
        }

        foreach (KeyValuePair<ItemData, int> pair in items)
        {
            ItemData item = pair.Key;
            int remaining = pair.Value;
            if (item == null || remaining <= 0) continue;

            int maxStack = Mathf.Max(1, item.maxStack);

            // AddItem과 같은 순서: 기존 묶음부터 채우고, 남으면 빈 칸을 쓴다
            for (int i = 0; i < MaxSlots && remaining > 0; i++)
            {
                if (simItems[i] != item || simCounts[i] >= maxStack) continue;
                int add = Mathf.Min(maxStack - simCounts[i], remaining);
                simCounts[i] += add;
                remaining -= add;
            }
            for (int i = 0; i < MaxSlots && remaining > 0; i++)
            {
                if (simItems[i] != null) continue;
                int add = Mathf.Min(maxStack, remaining);
                simItems[i] = item;
                simCounts[i] = add;
                remaining -= add;
            }

            if (remaining > 0) return false;
        }
        return true;
    }

    /// <summary>
    /// 여러 종류의 아이템을 한 번에 넣는다. 전부 들어갈 수 있을 때만 넣고 true를 돌려준다.
    /// 하나라도 안 들어가면 아무것도 넣지 않고 false를 돌려준다 (일부만 들어가 사라지는 일이 없다).
    /// </summary>
    public bool TryAddItems(IReadOnlyList<KeyValuePair<ItemData, int>> items)
    {
        if (!CanAddItems(items)) return false;
        if (items == null) return true;

        foreach (KeyValuePair<ItemData, int> pair in items)
        {
            if (pair.Key != null && pair.Value > 0) AddItem(pair.Key, pair.Value);
        }
        return true;
    }

    /// <summary>아이템을 넣는다. 자리가 모자라 넣지 못한 수량을 돌려준다 (전부 들어가면 0).</summary>
    public int AddItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return 0;
        int remaining = amount;
        for (int i = 0; i < MaxSlots && remaining > 0; i++)
        {
            if (slots[i].item == item && slots[i].count < item.maxStack)
            {
                int space = item.maxStack - slots[i].count;
                int addCount = Mathf.Min(space, remaining);
                slots[i].count += addCount;
                remaining -= addCount;
            }
        }
        for (int i = 0; i < MaxSlots && remaining > 0; i++)
        {
            if (slots[i].IsEmpty)
            {
                int addCount = Mathf.Min(item.maxStack, remaining);
                slots[i].item = item;
                slots[i].count = addCount;
                remaining -= addCount;
            }
        }
        NotifyInventoryChanged();
        return remaining;
    }

    public void RemoveItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return;
        int remaining = amount;
        for (int i = MaxSlots - 1; i >= 0 && remaining > 0; i--)
        {
            if (slots[i].item == item && !slots[i].IsEmpty)
            {
                int removeCount = Mathf.Min(slots[i].count, remaining);
                slots[i].count -= removeCount;
                remaining -= removeCount;

                if (slots[i].count <= 0) slots[i].Clear();
            }
        }

        // 아이템이 인벤토리에서 완전히 사라졌다면 퀵바 단축키에서도 제거 (유령 아이템 방지)
        if (GetItemCount(item) <= 0)
        {
            for (int i = 0; i < QuickBarSlots; i++)
            {
                if (quickbarItems[i] == item)
                {
                    quickbarItems[i] = null;
                }
            }
        }

        NotifyInventoryChanged();
    }

    public int GetItemCount(ItemData item)
    {
        if (item == null) return 0;
        int count = 0;
        for (int i = 0; i < MaxSlots; i++)
        {
            if (slots[i].item == item)
                count += slots[i].count;
        }
        return count;
    }

    /// <summary>
    /// 현재 선택된 퀵바 슬롯에 등록된 아이템을 반환합니다. (가방에 실제로 존재할 때만)
    /// </summary>
    public ItemData GetSelectedItem()
    {
        if (SelectedSlotIndex >= 0 && SelectedSlotIndex < QuickBarSlots)
        {
            ItemData shortcutItem = quickbarItems[SelectedSlotIndex];
            if (shortcutItem != null && GetItemCount(shortcutItem) > 0)
            {
                return shortcutItem;
            }
        }
        return null;
    }

    /// <summary>
    /// 현재 선택된 퀵바 슬롯의 아이템을 1개 소모합니다.
    /// </summary>
    public void ConsumeSelectedItem()
    {
        ItemData itemToConsume = GetSelectedItem();
        if (itemToConsume != null)
        {
            RemoveItem(itemToConsume, 1);
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  드래그 앤 드롭 (Drag & Drop) 처리
    // ═══════════════════════════════════════════════════════════
    private SlotUI draggedSlot;
    private GameObject dragIconObj;
    private UnityEngine.UI.Image dragIconImage;

    public void BeginDrag(SlotUI slot)
    {
        ItemData itemToDrag = null;
        if (slot.slotType == SlotType.Inventory)
        {
            itemToDrag = slots[slot.slotIndex].item;
        }
        else if (slot.slotType == SlotType.Quickbar)
        {
            itemToDrag = quickbarItems[slot.slotIndex];
        }

        if (itemToDrag == null) return;

        draggedSlot = slot;

        if (dragIconObj == null)
        {
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            dragIconObj = new GameObject("DragIcon");
            dragIconObj.transform.SetParent(canvas.transform, false);
            dragIconImage = dragIconObj.AddComponent<UnityEngine.UI.Image>();
            dragIconImage.raycastTarget = false;

            RectTransform rt = dragIconObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(60f, 60f); // 마우스에 따라다닐 아이콘 크기
        }

        dragIconObj.SetActive(true);
        dragIconObj.transform.SetAsLastSibling();
        dragIconImage.sprite = itemToDrag.icon;

        Cursor.visible = false; // 드래그 중 시스템 커서 숨기기
    }

    public void UpdateDrag(PointerEventData eventData)
    {
        if (draggedSlot != null && dragIconObj != null)
        {
            dragIconObj.transform.position = Input.mousePosition;
        }
    }

    public void EndDrag()
    {
        if (draggedSlot != null)
        {
            draggedSlot = null;
            if (dragIconObj != null) dragIconObj.SetActive(false);
            Cursor.visible = true; // 시스템 커서 복구
        }
    }

    public void HandleDrop(SlotUI dropTarget)
    {
        if (draggedSlot == null) return;
        if (draggedSlot == dropTarget) return;

        // 1. 가방 -> 가방 (인벤토리 내부 위치 교환)
        if (draggedSlot.slotType == SlotType.Inventory && dropTarget.slotType == SlotType.Inventory)
        {
            SwapSlots(draggedSlot.slotIndex, dropTarget.slotIndex);
        }
        // 2. 가방 -> 퀵바 (단축키 등록)
        else if (draggedSlot.slotType == SlotType.Inventory && dropTarget.slotType == SlotType.Quickbar)
        {
            LinkQuickbarSlot(dropTarget.slotIndex, draggedSlot.slotIndex);
        }
        // 3. 퀵바 -> 퀵바 (단축키 위치 교환)
        else if (draggedSlot.slotType == SlotType.Quickbar && dropTarget.slotType == SlotType.Quickbar)
        {
            ItemData temp = quickbarItems[draggedSlot.slotIndex];
            quickbarItems[draggedSlot.slotIndex] = quickbarItems[dropTarget.slotIndex];
            quickbarItems[dropTarget.slotIndex] = temp;
            NotifyInventoryChanged();
        }
        // 4. 퀵바 -> 가방 (단축키 해제)
        else if (draggedSlot.slotType == SlotType.Quickbar && dropTarget.slotType == SlotType.Inventory)
        {
            quickbarItems[draggedSlot.slotIndex] = null;
            NotifyInventoryChanged();
        }
    }
}
