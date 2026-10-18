using UnityEngine;

/// <summary>
/// 바 의자 앞 윗면의 놓는 자리 (흰 네모). 손님이 앉아 있는 동안만 보인다.
/// F 또는 오른쪽 클릭으로 손님이 원하는 술을 인벤토리에서 꺼내 놓으면 손님이 받아 마시고 돈을 낸다 (늦을수록 덜 낸다).
/// </summary>
public class BarServeSpot : MonoBehaviour, IInteractable, ISecondaryInteractable
{
    [Tooltip("이 자리가 속한 의자 번호 (PubCustomerManager의 seats 순서)")]
    [SerializeField] private int place;

    public void Setup(int seatIndex)
    {
        place = seatIndex;
    }

    public string GetPromptText()
    {
        PubCustomerManager pub = PubCustomerManager.Instance;
        DrinkOrderDisplay order = pub != null ? pub.OrderDisplayAt(place) : null;
        if (order == null || order.Drink == null) return string.Empty;

        string name = DrinkName(order.Drink);
        if (order.Served) return BrewingUtil.F("serve_prompt_drinking", name);
        InventoryManager inventory = InventoryManager.Instance;
        bool have = inventory != null && inventory.GetItemCount(order.Drink) > 0;
        return have ? BrewingUtil.F("serve_prompt", name) : BrewingUtil.F("serve_prompt_missing", name);
    }

    // E/왼쪽 클릭은 따로 하는 일이 없다 (내놓기는 F/오른쪽 클릭)
    public void Interact(GameObject player) { }

    /// <summary>F/오른쪽 클릭: 손님이 원하는 술을 인벤토리에서 꺼내 놓는다.</summary>
    public void SecondaryInteract(GameObject interactor)
    {
        PubCustomerManager pub = PubCustomerManager.Instance;
        if (pub != null) pub.TryServe(place);
    }

    private static string DrinkName(ItemData item)
    {
        return LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText(item.itemID) : item.itemName;
    }
}
