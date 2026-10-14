using UnityEngine;

/// <summary>
/// 플레이어가 타서 직접 몰 수 있는 차. 예전 방식 차(CarAI)와 새 방식 차(RoadCar)가 함께 구현한다.
/// </summary>
public interface IDrivableCar
{
    /// <summary>플레이어가 타는 순간: 스스로 달리던 것을 멈추고 맡아 둔 자리(주차칸, 교차로 순서)를 내놓는다.</summary>
    void BeginPlayerControl();

    /// <summary>플레이어가 내린 순간: 다시 스스로 달리거나, 달릴 수 없는 곳이면 그 자리에 서 있는다.</summary>
    void EndPlayerControl();

    /// <summary>플레이어가 모는 동안 매 물리 프레임 불린다 (다른 차들이 이 차의 방향과 속도를 알 수 있게).</summary>
    void OnPlayerDriving(Vector2 forward, float speed);
}
