using UnityEngine;

/// <summary>
/// E키 상호작용(IInteractable)과 별개로, F키로 하는 두 번째 동작이 있는 대상.
/// 예: 바 선반의 발효통은 E로 "지하로 내리기", F로 "술 한 번 뽑기".
/// 안내 문구는 IInteractable.GetPromptText()에 두 동작을 함께 적는다.
/// </summary>
public interface ISecondaryInteractable
{
    /// <summary>플레이어가 F키를 눌렀을 때 호출된다 (누른 순간 한 번).</summary>
    void SecondaryInteract(GameObject interactor);
}
