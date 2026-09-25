using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody2D))]
public class CarAI : MonoBehaviour
{
    [Header("Car Settings")]
    public float maxSpeed = 7f;
    public float acceleration = 10f;
    public float deceleration = 15f;
    public float detectionDistance = 5.0f; // 레이더 원복
    public Vector2 currentDirection = Vector2.up;

    public bool isWaitingAtIntersection = false;
    public float waitTimer = 0f;
    private bool hasCrossed = false; 
    private bool isRegistered = false;

    private Rigidbody2D rb;
    private float currentSpeed = 0f;

    // 수학적 교차로 감지를 위한 변수
    private Vector2 intersectionCenter = new Vector2(0.5f, 0.5f);
    private float brakeDistance = 7.5f; // 부드러운 제동을 위해 약간 멀리서 브레이크 시작

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    public void GiveRightOfWay()
    {
        isWaitingAtIntersection = false;
        hasCrossed = true; 
    }

    void FixedUpdate()
    {
        // 교차로 접근 감지 (수학적 거리) - 부드러운 제동
        if (!hasCrossed && !isWaitingAtIntersection)
        {
            float distToCenter = Vector2.Distance(transform.position, intersectionCenter);
            if (distToCenter <= brakeDistance)
            {
                isWaitingAtIntersection = true;
                waitTimer = 0f; // 타이머 시작
            }
        }

        // 확실한 등록 보장 (싱글톤 활용)
        if (isWaitingAtIntersection && !isRegistered)
        {
            if (IntersectionManager.Instance != null)
            {
                IntersectionManager.Instance.RegisterCar(this);
                isRegistered = true;
            }
        }

        // 대기 시간 증가
        if (isWaitingAtIntersection)
        {
            waitTimer += Time.fixedDeltaTime;
        }

        bool shouldStop = false;

        // 빈틈없는 BoxCast 레이더 (3방향 쏠 필요 없이 차량 폭 전체를 커버)
        float angle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg - 90f;
        Vector2 boxSize = new Vector2(1.4f, 0.1f); // 차량 폭(1.5)보다 살짝 작은 1.4 크기의 박스
        Vector2 origin = (Vector2)transform.position + currentDirection * 1.25f; // 앞범퍼 위치
        
        RaycastHit2D[] hits = Physics2D.BoxCastAll(origin, boxSize, angle, currentDirection, detectionDistance);
        
        foreach (var hit in hits)
        {
            if (hit.collider != null && hit.collider.gameObject != gameObject)
            {
                if (hit.collider.isTrigger) continue;

                CarAI otherCar = hit.collider.GetComponent<CarAI>();
                if (otherCar != null)
                {
                    // 다른 차선의 차가 교차로 정지선에서 '대기 중'이라면 무시함 (내 갈 길 감)
                    if (otherCar.isWaitingAtIntersection && otherCar.currentDirection != this.currentDirection)
                    {
                        continue;
                    }
                    
                    shouldStop = true;
                    break;
                }

                if (hit.collider.CompareTag("Player") || hit.collider.CompareTag("NPC"))
                {
                    shouldStop = true;
                    break;
                }
            }
        }

        float targetSpeed = (shouldStop || isWaitingAtIntersection) ? 0f : maxSpeed;
        float accel = (targetSpeed < currentSpeed) ? deceleration : acceleration;
        
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.fixedDeltaTime);
        rb.linearVelocity = currentDirection * currentSpeed;

        if (Mathf.Abs(transform.position.x) > 50f || Mathf.Abs(transform.position.y) > 50f)
        {
            Destroy(gameObject);
        }
    }
}
