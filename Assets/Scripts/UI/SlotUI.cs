using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public enum SlotType { Inventory, Quickbar }

/// <summary>
/// 인벤토리의 개별 슬롯을 시각적으로 나타내는 UI 컴포넌트입니다.
/// </summary>
public class SlotUI : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    public SlotType slotType = SlotType.Inventory;
    public int slotIndex; // 전체 인벤토리 중 몇 번째 인덱스인지 (0~24), 혹은 퀵바 인덱스(0~4)

    [SerializeField] private Image iconImage;
    [SerializeField] private TextMeshProUGUI countText;
    [SerializeField] private Image highlightImage;

    /// <summary>
    /// 전달받은 아이템 데이터와 수량을 기반으로 슬롯 UI를 갱신합니다.
    /// </summary>
    public void UpdateSlot(ItemData item, int count)
    {
        // 아이템이 있고, 개수가 1개 이상일 때만 표시 (0개면 즉시 숨김)
        if (item != null && count > 0)
        {
            if (iconImage != null)
            {
                iconImage.sprite = item.icon;
                iconImage.enabled = true;
                iconImage.color = Color.white;
            }
            if (countText != null)
            {
                countText.text = count > 1 ? count.ToString() : "";
            }
        }
        else
        {
            if (iconImage != null)
            {
                iconImage.sprite = null;
                iconImage.enabled = false;
                iconImage.color = Color.white;
            }
            if (countText != null)
            {
                countText.text = "";
            }
        }
    }

    /// <summary>
    /// 이 슬롯이 선택되었는지에 따라 테두리(회색 사각형)를 활성화/비활성화합니다.
    /// </summary>
    public void SetHighlight(bool isSelected)
    {
        if (highlightImage != null)
        {
            highlightImage.enabled = isSelected;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // 가방(Inventory) 슬롯을 클릭했을 때만 가방 커서를 이동
        // 퀵바(Quickbar) 슬롯을 클릭하면 가방 커서에 영향을 주지 않음
        if (slotType == SlotType.Inventory)
        {
            if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen)
            {
                FullInventoryUI.Instance.SetCursorIndex(slotIndex);
            }
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (InventoryManager.Instance != null) InventoryManager.Instance.BeginDrag(this);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (InventoryManager.Instance != null) InventoryManager.Instance.UpdateDrag(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (InventoryManager.Instance != null) InventoryManager.Instance.EndDrag();
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (InventoryManager.Instance != null) InventoryManager.Instance.HandleDrop(this);
    }
}
