using UnityEngine;
using System.Collections.Generic;

public enum TurnIntent { Straight, TurnLeft, TurnRight }

[RequireComponent(typeof(Rigidbody2D))]
public class CarAI : MonoBehaviour
{
    [Header("Speed Settings")]
    public float normalSpeed = 5.0f;     // 평상시 직진 주행 기본 속도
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

    public enum CarState { Normal, EnteringPub, Parked, ExitingPub }
    public CarState state = CarState.Normal;
    
    [Header("Pub Parking")]
    public bool isCustomerCar = false;
    private int parkingSlotIndex = -1;
    private Transform currentTargetSpot;
    private float parkedTimer = 0f;
    private bool isInitialized = false;

    public bool isBlinkingLeft = false;
    public bool isBlinkingRight = false;
    private bool isBlinkerOn = false;
    private float blinkerTimer = 0f;

    [Header("Honk Settings")]
    public float honkWaitTime = 2.5f;       // 정체 후 경적 울리기까지의 대기 시간
    public float honkCooldown = 3.5f;       // 경적 재사용 대기 시간
    public float honkRadius = 3.5f;         // 경적 영향 반경
    public GameObject honkVisualPrefab;     // 말풍선 스프라이트/UI
    public AudioClip honkSound;             // 경적 사운드 클립

    private float blockageTimer = 0f;
    private float lastHonkTime = -999f;
    private float showHonkVisualTimer = 0f;
    private AudioSource audioSource;

    private Rigidbody2D rb;
    private float currentSpeed = 0f;
    private Vector2 intersectionCenter = new Vector2(0.5f, 0.5f);
    private float brakeDistance = 7.5f; 

    // 베지어 곡선 회전 관련 변수
    private bool isTurning = false;
    private float turnProgress = 0f;
    private float estimatedCurveLength = 1f;
    private Vector2 p0, p1, p2;

    private GameObject blinkerLeftObj;
    private GameObject blinkerRightObj;
    private SpriteRenderer blinkerLeftSR;
    private SpriteRenderer blinkerRightSR;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        // 테스트 환경 등에서 3D 거리 감쇄로 인해 안 들리는 것을 방지 (2D 사운드로 고정)
        audioSource.spatialBlend = 0f; 
        audioSource.playOnAwake = false;
        audioSource.volume = 1.0f;
        audioSource.mute = false;

        Sprite circleSprite = CreateCircleSprite();
        blinkerLeftObj = CreateBlinker("Blinker_Left", circleSprite, new Vector3(-0.5f, 0.8f, 0f));
        blinkerRightObj = CreateBlinker("Blinker_Right", circleSprite, new Vector3(0.5f, 0.8f, 0f));
        
        blinkerLeftSR = blinkerLeftObj.GetComponent<SpriteRenderer>();
        blinkerRightSR = blinkerRightObj.GetComponent<SpriteRenderer>();
    }

    private Sprite CreateCircleSprite()
    {
        int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2(size / 2f, size / 2f);
        float radius = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                pixels[y * size + x] = (Vector2.Distance(new Vector2(x, y), center) <= radius) ? Color.white : Color.clear;
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private GameObject CreateBlinker(string name, Sprite sprite, Vector3 localPos)
    {
        GameObject blinker = new GameObject(name);
        blinker.transform.SetParent(transform);
        blinker.transform.localPosition = localPos;
        blinker.transform.localRotation = Quaternion.identity;
        
        SpriteRenderer sr = blinker.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(1f, 0.5f, 0f); // 주황색
        sr.sortingOrder = 100; // 차체보다 항상 위에 렌더링되도록 +100
        
        blinker.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
        sr.enabled = false;
        
        return blinker;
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
        if (!isInitialized && spawnDirection != Vector2.zero)
        {
            if (spawnDirection.x < -0.5f && Random.value < 0.2f)
            {
                isCustomerCar = true;
            }
            isInitialized = true;
        }

        if (state == CarState.Parked)
        {
            rb.linearVelocity = Vector2.zero;
            parkedTimer -= Time.fixedDeltaTime;
            if (parkedTimer <= 0f)
            {
                PubParkingManager.Instance.ReleaseSlot(parkingSlotIndex);
                Destroy(gameObject); // 임시 출차 처리
            }
            return;
        }

        if (state == CarState.Normal && isCustomerCar && PubParkingManager.Instance != null && PubParkingManager.Instance.entranceNode != null)
        {
            float distToEntrance = Vector2.Distance(transform.position, PubParkingManager.Instance.entranceNode.position);
            // 전방 2타일 근접
            if (distToEntrance <= 2.0f && transform.position.x > PubParkingManager.Instance.entranceNode.position.x)
            {
                Transform spot;
                int idx;
                if (PubParkingManager.Instance.TryReserveSlot(out spot, out idx))
                {
                    parkingSlotIndex = idx;
                    currentTargetSpot = spot;
                    state = CarState.EnteringPub;
                    
                    p0 = transform.position;
                    p1 = PubParkingManager.Instance.entranceNode.position;
                    p2 = spot.position;
                    
                    turnProgress = 0f;
                    estimatedCurveLength = (Vector2.Distance(p0, p1) + Vector2.Distance(p1, p2)) * 0.85f;
                    if (estimatedCurveLength < 0.1f) estimatedCurveLength = 0.1f;
                }
                else
                {
                    isCustomerCar = false;
                }
            }
        }

        float distToCenter = Vector2.Distance(transform.position, intersectionCenter);

        // 코너 진입 1.5 ~ 2.5타일 전 깜빡이 작동
        if (!hasCrossed && distToCenter <= brakeDistance + 2.5f)
        {
            if (intent == TurnIntent.TurnLeft) isBlinkingLeft = true;
            if (intent == TurnIntent.TurnRight) isBlinkingRight = true;
        }

        if (isBlinkingLeft || isBlinkingRight)
        {
            blinkerTimer += Time.fixedDeltaTime;
            if (blinkerTimer >= 0.25f)
            {
                blinkerTimer = 0f;
                isBlinkerOn = !isBlinkerOn;
            }
        }
        else
        {
            isBlinkerOn = false;
            blinkerTimer = 0f;
        }

        if (blinkerLeftSR != null) blinkerLeftSR.enabled = isBlinkingLeft && isBlinkerOn;
        if (blinkerRightSR != null) blinkerRightSR.enabled = isBlinkingRight && isBlinkerOn;

        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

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
        else if (isTurning) targetSpeed = normalSpeed * 0.8f; // 코너링 80%
        else if (state == CarState.EnteringPub) targetSpeed = normalSpeed * 0.4f; // 주차장 진입 시 40% 감속
        
        // 브레이크 밟을 땐 deceleration, 감속(코너 진입)할 땐 acceleration * 2, 가속할 땐 acceleration
        float accel = (targetSpeed < currentSpeed) ? (shouldStop ? deceleration : acceleration * 2f) : acceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.fixedDeltaTime);
        
        // 정체 타이머 및 클랙슨 로직
        if (currentSpeed <= 0.1f && shouldStop)
        {
            blockageTimer += Time.fixedDeltaTime;
            if (blockageTimer >= honkWaitTime && Time.time >= lastHonkTime + honkCooldown)
            {
                PlayHonk();
                lastHonkTime = Time.time;
                blockageTimer = 0f;
            }
        }
        else
        {
            blockageTimer = 0f;
        }

        // 이동 및 회전 로직
        if (isTurning || state == CarState.EnteringPub)
        {
            if (currentSpeed > 0.01f) // 차가 멈춰있지 않을 때만 곡선 진행
            {
                turnProgress += (currentSpeed * Time.fixedDeltaTime) / estimatedCurveLength;
                
                if (turnProgress >= 1.0f) // 회전 완료
                {
                    turnProgress = 1.0f;
                    if (state == CarState.EnteringPub)
                    {
                        state = CarState.Parked;
                        parkedTimer = 15f; // 주차 대기 시간
                        currentSpeed = 0f;
                        transform.position = p2;
                        transform.rotation = currentTargetSpot.rotation;
                        PubParkingManager.Instance.OccupySlot(parkingSlotIndex);
                        rb.linearVelocity = Vector2.zero;
                    }
                    else
                    {
                        isTurning = false;
                        isBlinkingLeft = false;
                        isBlinkingRight = false;
                        isBlinkerOn = false;
                        if (blinkerLeftSR != null) blinkerLeftSR.enabled = false;
                        if (blinkerRightSR != null) blinkerRightSR.enabled = false;
                        currentDirection = GetExitDirection(spawnDirection, intent);
                        
                        float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                        transform.rotation = Quaternion.Euler(0, 0, rotAngle - 90f);
                    }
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

    private void PlayHonk()
    {
        // 사운드 재생
        if (audioSource != null && honkSound != null)
        {
            audioSource.PlayOneShot(honkSound);
        }

        // 시각 연출 (프리팹 또는 Gizmo)
        showHonkVisualTimer = 0.5f;
        if (honkVisualPrefab != null)
        {
            GameObject visual = Instantiate(honkVisualPrefab, transform.position + Vector3.up * 1.5f, Quaternion.identity);
            Destroy(visual, 0.8f);
        }

        // 구스 연동
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, honkRadius);
        foreach (var hit in hits)
        {
            CanadaGoose goose = hit.GetComponent<CanadaGoose>();
            if (goose != null)
            {
                goose.OnHeardCarHonk(transform.position);
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, honkRadius);
    }

    void OnDrawGizmos()
    {
        // 경적(클랙슨) 시각 연출 (Gizmo 말풍선)
        if (showHonkVisualTimer > 0f)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawSphere(transform.position + Vector3.up * 1.5f, 0.3f);
        }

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
