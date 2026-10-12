using UnityEngine;

/// <summary>
/// 바 술통 선반의 자리 하나. 플레이어가 다가가면 자리 상태를 안내하고,
/// 술통이 있으면 E로 술을 꺼낼 수 있다 (임시 기능: BarKegShelf.TryTakeAll 참고).
/// </summary>
public class BarKegSlot : MonoBehaviour, IInteractable
{
    [SerializeField] private BarKegShelf shelf;
    [Tooltip("자리 번호 (0 = 맨 오른쪽)")]
    [SerializeField] private int slotIndex;

    public void Setup(BarKegShelf owner, int index)
    {
        shelf = owner;
        slotIndex = index;
    }

    public string GetPromptText()
    {
        if (shelf == null) return string.Empty;

        int number = slotIndex + 1;
        switch (shelf.GetState(slotIndex))
        {
            case KegSlotState.Filled:
                BrewRecipe recipe = shelf.GetRecipe(slotIndex);
                string drink = recipe != null ? recipe.GetDisplayName() : string.Empty;
                return BrewingUtil.F("bar_keg_prompt_take", number, drink, shelf.GetAmount(slotIndex));
            case KegSlotState.Reserved:
                return BrewingUtil.F("bar_keg_prompt_reserved", number);
            default:
                return BrewingUtil.F("bar_keg_prompt_empty", number);
        }
    }

    public void Interact(GameObject player)
    {
        if (shelf != null) shelf.TryTakeAll(slotIndex);
    }
}
