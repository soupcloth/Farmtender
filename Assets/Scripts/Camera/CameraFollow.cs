using UnityEngine;

/// <summary>
/// 지정된 타겟(플레이어)을 부드러운 가감속(SmoothDamp)을 이용해 자연스럽게 추적하는 카메라 스크립트입니다.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Header("Targeting")]
    [Tooltip("카메라가 따라다닐 타겟 (보통 플레이어)")]
    public Transform target;

    [Header("Follow Settings")]
    [Tooltip("카메라가 타겟에 도달하는 데 걸리는 근사 시간 (값이 클수록 묵직하고 느긋하게 따라옵니다)")]
    public float smoothTime = 1.0f; // 매우 느긋하게 따라옴

    [Tooltip("이 반경 안에서는 타겟이 움직여도 카메라는 고정되어 있습니다 (데드존)")]
    public float deadZoneRadius = 2.5f; // 너무 휙휙 바뀌지 않게 여유 공간 부여

    // SmoothDamp에서 내부적으로 사용하는 속도 참조 변수
    private Vector3 currentVelocity = Vector3.zero;

    private void LateUpdate()
    {
        if (target == null) return;

        Vector2 camPos = new Vector2(transform.position.x, transform.position.y);
        Vector2 targetPos = new Vector2(target.position.x, target.position.y);

        float distance = Vector2.Distance(camPos, targetPos);

        Vector3 desiredPosition = transform.position;

        // 타겟이 데드존을 벗어나면 목표 위치 업데이트
        if (distance > deadZoneRadius)
        {
            Vector2 direction = (targetPos - camPos).normalized;
            Vector2 targetDestination = targetPos - (direction * deadZoneRadius);
            desiredPosition = new Vector3(targetDestination.x, targetDestination.y, transform.position.z);
        }

        // SmoothDamp를 사용하면 스프링처럼 부드럽게 가속 및 감속(S곡선)하여 훨씬 자연스럽습니다.
        transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, smoothTime);
    }
}
