using UnityEngine;

/// <summary>
/// 바 발효통 선반의 자리 하나. 플레이어가 다가가면 자리 상태를 안내하고,
/// 발효통이 놓여 있으면 F로 술을 한 번 뽑고, E로 "지하로 내릴 통 고르기" 화면을 연다 (이 자리가 미리 선택된다).
/// </summary>
public class BarKegSlot : MonoBehaviour, IInteractable, ISecondaryInteractable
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
                FermentationTank tank = shelf.GetTank(slotIndex);
                BrewRecipe recipe = tank != null ? tank.Recipe : null;
                // 술이 남아 있으면 "뽑기(남은 횟수) + 내리기", 빈 통이면 "내리기"만 안내한다
                if (recipe != null && tank.PoursLeft > 0)
                    return BrewingUtil.F("bar_keg_prompt_pour", recipe.GetDisplayName(), tank.PoursLeft, tank.PoursMax);
                return BrewingUtil.F("bar_keg_prompt_lower", number);
            case KegSlotState.Reserved:
                return BrewingUtil.F("bar_keg_prompt_reserved", number);
            default:
                return BrewingUtil.F("bar_keg_prompt_empty", number);
        }
    }

    public void Interact(GameObject player)
    {
        if (shelf == null || !shelf.IsFilled(slotIndex)) return;
        if (BrewingUIManager.Instance != null) BrewingUIManager.Instance.OpenLowering(slotIndex);
    }

    /// <summary>F키: 이 자리의 발효통에서 술을 한 번 뽑아 인벤토리에 넣는다.</summary>
    public void SecondaryInteract(GameObject interactor)
    {
        if (shelf != null) shelf.TryPour(slotIndex);
    }
}
