using UnityEngine;

public interface IInteractable
{
    /// <summary>
    /// 플레이어에게 표시할 상호작용 안내 문구를 반환합니다. (예: "대화하기", "양조통 열기")
    /// </summary>
    string GetPromptText();

    /// <summary>
    /// 플레이어가 상호작용 키를 눌렀을 때 호출되는 로직입니다.
    /// </summary>
    /// <param name="player">상호작용을 시도한 플레이어 게임오브젝트</param>
    void Interact(GameObject player);
}
