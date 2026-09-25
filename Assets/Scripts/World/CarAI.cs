using UnityEngine;
using System.Collections.Generic;

public enum TurnIntent { Straight, TurnLeft, TurnRight }

[RequireComponent(typeof(Rigidbody2D))]
public class CarAI : MonoBehaviour
{
    [Header("Speed Settings")]
    public float normalSpeed = 5.0f;     // 평상시 직진 주행 기본 속도
    public float turnSpeedMin = 2.0f;    // 회전 구간 최저 감속 속도
    public float acceleration = 3.5f;    // 가속도
    public float deceleration = 15f;     // 장애물 감지 시 급브레이크 감속도
    
    [Header("Car Settings")]
    public float detectionDistance = 5.0f; 
    public Vector2 spawnDirection;
    public Vector2 currentDirection = Vector2.up;
    public TurnIntent intent = TurnIntent.Straight;

    public bool isWaitingAtIntersection = false;
    public float waitTimer = 0f;
    private bool hasCrossed = false; 
    private bool isRegistered = false;

    public bool isBlinkingLeft = false;
    public bool isBlinkingRight = false;

    private Rigidbody2D rb;
    private float currentSpeed = 0f;
    private Vector2 intersectionCenter = new Vector2(0.5f, 0.5f);
    private float brakeDistance = 7.5f; 

    // 베지어 곡선 회전 관련 변수
    private bool isTurning = false;
    private float turnProgress = 0f;
    private float estimatedCurveLength = 1f;
    private Vector2 p0, p1, p2;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    public void GiveRightOfWay()
    {
        isWaitingAtIntersection = false;
        hasCrossed = true; 
        
        if (intent != TurnIntent.Straight)
        {
            p0 = transform.position; // P0: 진입점
            Vector2 targetDir = GetExitDirection(spawnDirection, intent);
            
            // P1: 모퉁이 안쪽 교차점 (꺾임목)
            Vector2 perpAxis = new Vector2(-spawnDirection.y, spawnDirection.x);
            float lateralDist = Vector2.Dot(p0 - intersectionCenter, perpAxis);
            Vector2 targetPerpAxis = new Vector2(-targetDir.y, targetDir.x);
            Vector2 targetLanePoint = intersectionCenter + targetPerpAxis * lateralDist;
            
            if (Mathf.Abs(spawnDirection.x) < 0.1f) p1 = new Vector2(transform.position.x, targetLanePoint.y);
            else p1 = new Vector2(targetLanePoint.x, transform.position.y);
            
            // P2: 목표 차선 진입 정렬 지점
            p2 = p1 + targetDir * 3.5f; 
            
            isTurning = true;
            turnProgress = 0f;
            
            // 곡선 길이 근사치 계산 (직선 거리의 합보다 실제 곡선은 살짝 짧으므로 0.85 곱함)
            estimatedCurveLength = (Vector2.Distance(p0, p1) + Vector2.Distance(p1, p2)) * 0.85f;
            if (estimatedCurveLength < 0.1f) estimatedCurveLength = 0.1f; // 0 나누기 방지
        }
    }

    private Vector2 GetExitDirection(Vector2 origin, TurnIntent intent)
    {
        if (intent == TurnIntent.TurnRight) return new Vector2(origin.y, -origin.x);
        if (intent == TurnIntent.TurnLeft) return new Vector2(-origin.y, origin.x);
        return origin;
    }

    void FixedUpdate()
    {
        float distToCenter = Vector2.Distance(transform.position, intersectionCenter);

        if (!hasCrossed && distToCenter <= brakeDistance + 3.0f)
        {
            if (intent == TurnIntent.TurnLeft) isBlinkingLeft = true;
            if (intent == TurnIntent.TurnRight) isBlinkingRight = true;
        }

        if (!hasCrossed && !isWaitingAtIntersection)
        {
            if (distToCenter <= brakeDistance)
            {
                isWaitingAtIntersection = true;
                waitTimer = 0f; 
            }
        }

        if (isWaitingAtIntersection && !isRegistered)
        {
            if (IntersectionManager.Instance != null)
            {
                IntersectionManager.Instance.RegisterCar(this);
                isRegistered = true;
            }
        }

        if (isWaitingAtIntersection)
        {
            waitTimer += Time.fixedDeltaTime;
        }

        bool shouldStop = false;

        // 레이더 감지 로직 (회전 중에는 범위를 줄여 오작동 방지)
        float activeDetectionDistance = isTurning ? 1.0f : detectionDistance;
        
        float boxAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg - 90f;
        Vector2 boxSize = hasCrossed ? new Vector2(1.0f, 0.1f) : new Vector2(1.4f, 0.1f); 
        Vector2 origin = (Vector2)transform.position + currentDirection * 1.25f; 
        
        RaycastHit2D[] hits = Physics2D.BoxCastAll(origin, boxSize, boxAngle, currentDirection, activeDetectionDistance);
        
        foreach (var hit in hits)
        {
            if (hit.collider != null && hit.collider.gameObject != gameObject)
            {
                if (hit.collider.isTrigger) continue;

                CarAI otherCar = hit.collider.GetComponent<CarAI>();
                if (otherCar != null)
                {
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

        // 가속 및 감속 로직 (장애물 > 회전 감속 > 정상 주행)
        float targetSpeed = normalSpeed;
        if (shouldStop || isWaitingAtIntersection) targetSpeed = 0f;
        else if (isTurning) targetSpeed = normalSpeed * 0.8f; // 직진 주행 속도의 0.8배로 코너링
        
        // 브레이크 밟을 땐 deceleration, 감속(코너 진입)할 땐 acceleration * 2, 가속할 땐 acceleration
        float accel = (targetSpeed < currentSpeed) ? (shouldStop ? deceleration : acceleration * 2f) : acceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.fixedDeltaTime);
        
        // 이동 및 회전 로직
        if (isTurning)
        {
            if (currentSpeed > 0.01f) // 차가 멈춰있지 않을 때만 곡선 진행
            {
                turnProgress += (currentSpeed * Time.fixedDeltaTime) / estimatedCurveLength;
                
                if (turnProgress >= 1.0f) // 회전 완료
                {
                    turnProgress = 1.0f;
                    isTurning = false;
                    currentDirection = GetExitDirection(spawnDirection, intent);
                    
                    float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0, 0, rotAngle - 90f); // 완전히 직진으로 정렬
                }
                else
                {
                    // 베지어 곡선(Quadratic Bezier) 수학 모델
                    float u = 1f - turnProgress;
                    Vector2 newPos = (u * u * p0) + (2f * u * turnProgress * p1) + (turnProgress * turnProgress * p2);
                    
                    // 곡선의 접선(Tangent)을 구해 진행 방향(currentDirection) 동기화
                    Vector2 tangent = 2f * u * (p1 - p0) + 2f * turnProgress * (p2 - p1);
                    if (tangent.sqrMagnitude > 0.01f)
                    {
                        currentDirection = tangent.normalized;
                    }
                    
                    rb.MovePosition(newPos);
                    
                    // 이동 방향을 향해 부드럽게 조향 (RotateTowards)
                    float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                    Quaternion targetRot = Quaternion.Euler(0, 0, rotAngle - 90f);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 250f * Time.fixedDeltaTime);
                }
            }
            else
            {
                // 정지 상태에서도 물리 관성은 리셋
                rb.linearVelocity = Vector2.zero; 
            }
        }
        else // 직진 상태 (DriveState)
        {
            rb.linearVelocity = currentDirection * currentSpeed;
        }

        if (Mathf.Abs(transform.position.x) > 50f || Mathf.Abs(transform.position.y) > 50f)
        {
            if (IntersectionManager.Instance != null)
            {
                IntersectionManager.Instance.NotifyCarCleared(this);
            }
            Destroy(gameObject);
        }
    }

    void OnDrawGizmos()
    {
        if (intent != TurnIntent.Straight && hasCrossed && isTurning)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(p0, 0.2f); // 시작점(P0)
            
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(p1, 0.2f); // 꺾임목(P1)
            
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(p2, 0.2f); // 정렬점(P2)
            
            // 베지어 곡선 그리기
            Gizmos.color = Color.cyan;
            Vector2 previousPoint = p0;
            for (int i = 1; i <= 10; i++)
            {
                float t = i / 10f;
                float u = 1f - t;
                Vector2 point = (u * u * p0) + (2f * u * t * p1) + (t * t * p2);
                Gizmos.DrawLine(previousPoint, point);
                previousPoint = point;
            }
        }
    }
}
