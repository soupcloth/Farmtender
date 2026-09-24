using UnityEngine;
using TMPro;

/// <summary>
/// 인벤토리 매니저의 데이터를 모니터링하여 하단 퀵바 UI(5칸) 전체를 갱신하는 뷰 스크립트입니다.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    [Tooltip("퀵바에 할당된 5개(10개)의 슬롯 UI 배열")]
    [SerializeField] private SlotUI[] slots;
    
    [Tooltip("현재 선택된 아이템의 이름을 표시할 텍스트")]
    [SerializeField] private TextMeshProUGUI selectedItemNameText;

    /// <summary>
    /// 현재 마우스 휠 스크롤 / 숫자키로 선택 중인 퀵바 슬롯 인덱스 (0~4)
    /// </summary>
    public int CurrentSelectedIndex { get; private set; } = 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        // 씬 재생성을 안 하더라도 10개로 자동 확장 및 레이아웃 강제 업데이트
        RectTransform qbRt = GetComponent<RectTransform>();
        if (qbRt != null) qbRt.sizeDelta = new Vector2(1200f, 160f);

        UnityEngine.UI.HorizontalLayoutGroup hlg = GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        if (hlg != null)
        {
            hlg.padding = new RectOffset(30, 30, 30, 30);
            hlg.spacing = 15f;
        }

        // 퀵바 배경을 완전 불투명하고 더 밝게(0.3) 만듭니다.
        UnityEngine.UI.Image bgImage = GetComponent<UnityEngine.UI.Image>();
        if (bgImage == null) bgImage = gameObject.AddComponent<UnityEngine.UI.Image>();
        bgImage.color = new Color(0.3f, 0.3f, 0.3f, 1f); // 완전 불투명, 밝은 회색

        // 기존 5개 슬롯을 10개로 복제
        if (slots != null && slots.Length < InventoryManager.QuickBarSlots)
        {
            SlotUI[] newSlots = new SlotUI[InventoryManager.QuickBarSlots];
            for (int i = 0; i < slots.Length; i++)
            {
                newSlots[i] = slots[i];
            }
            for (int i = slots.Length; i < InventoryManager.QuickBarSlots; i++)
            {
                GameObject clone = Instantiate(slots[0].gameObject, transform);
                clone.name = $"Slot_{i}";
                newSlots[i] = clone.GetComponent<SlotUI>();
                
                // 새로 복제된 슬롯의 Highlight 이미지 끄기
                newSlots[i].SetHighlight(false);
            }
            slots = newSlots;
        }

        // 모든 퀵바 슬롯의 크기를 키우고 타입/인덱스 강제 지정
        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null) 
                {
                    slots[i].slotType = SlotType.Quickbar;
                    slots[i].slotIndex = i; // 인덱스 강제 부여
                    
                    RectTransform slotRt = slots[i].GetComponent<RectTransform>();
                    if (slotRt != null) slotRt.sizeDelta = new Vector2(100f, 100f);
                }
            }
        }

        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged += RefreshUI;
            InventoryManager.Instance.OnSelectedSlotChanged += UpdateHighlight;
            
            // 초기 동기화
            RefreshUI();
            CurrentSelectedIndex = InventoryManager.Instance.SelectedSlotIndex;
            UpdateHighlight(CurrentSelectedIndex);
        }

        if (LocalizationManager.Instance != null)
        {
            LocalizationManager.Instance.OnLanguageChanged += OnLanguageChanged;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged -= RefreshUI;
            InventoryManager.Instance.OnSelectedSlotChanged -= UpdateHighlight;
        }

        if (LocalizationManager.Instance != null)
        {
            LocalizationManager.Instance.OnLanguageChanged -= OnLanguageChanged;
        }
    }

    private void OnLanguageChanged()
    {
        UpdateHighlight(CurrentSelectedIndex);
    }

    /// <summary>
    /// 실제 슬롯 데이터를 읽어와 아이콘과 수량을 갱신합니다 (퀵바 5칸).
    /// </summary>
    public void RefreshUI()
    {
        if (InventoryManager.Instance == null) return;

        var items = InventoryManager.Instance.quickbarItems;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;

            if (i < items.Length && items[i] != null)
            {
                ItemData shortcutItem = items[i];
                int count = InventoryManager.Instance.GetItemCount(shortcutItem);
                
                // 껍데기 세팅이므로 인벤토리에 아이템이 없어도 (count == 0) 아이콘은 표시하여 단축키가 지정되어 있음을 알립니다.
                // 만약 count가 0일 때 슬롯을 완전히 비우고 싶다면 아래 UpdateSlot 로직을 수정하세요.
                slots[i].UpdateSlot(shortcutItem, count);
            }
            else
            {
                slots[i].UpdateSlot(null, 0); // 등록 해제된 칸
            }
        }
        
        UpdateSelectedItemText();
    }

    /// <summary>
    /// 현재 인덱스에 해당하는 슬롯만 하이라이트(회색 사각형)를 켜고, CurrentSelectedIndex를 갱신합니다.
    /// </summary>
    private void UpdateHighlight(int index)
    {
        CurrentSelectedIndex = index;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                slots[i].SetHighlight(i == index);
            }
        }
        UpdateSelectedItemText();
    }

    private void UpdateSelectedItemText()
    {
        if (selectedItemNameText != null && InventoryManager.Instance != null)
        {
            ItemData selectedItem = InventoryManager.Instance.GetSelectedItem();
            if (selectedItem != null && InventoryManager.Instance.GetItemCount(selectedItem) > 0)
            {
                string localizedName = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText(selectedItem.itemID) : selectedItem.itemName;
                selectedItemNameText.text = localizedName;
            }
            else
            {
                selectedItemNameText.text = "";
            }
        }
    }
}
