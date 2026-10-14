using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum TurnIntent { Straight, TurnLeft, TurnRight }

[RequireComponent(typeof(Rigidbody2D))]
public class CarAI : MonoBehaviour, IDrivableCar
{
    [Header("Speed Settings")]
    public float normalSpeed = 5.0f;     
    public float acceleration = 3.5f;    
    public float deceleration = 15f;     
    
    [Header("Car Settings")]
    public float detectionDistance = 5.0f; 
    [SerializeField] private float radarConeAngle = 30f; // 부채꼴 총 시야각 (기본 30도, 정면 ±15도)
    [SerializeField] private float raySideOffset = 0.5f; // 차량 모서리 좌/우 끝 오프셋 (차폭 절반)
    [SerializeField] private float rayForwardOffset = 1.0f; // 차량 정면 끝 오프셋
    public Vector2 spawnDirection;
    public Vector2 currentDirection = Vector2.up;
    public TurnIntent intent = TurnIntent.Straight;
    private bool isObstacleDetected = false;
    private bool isLeftRayHit = false;
    private bool isRightRayHit = false;
    private float currentEffectiveRadarDist = 5.0f;
    private bool isPathBlocked = false;
    private Collider2D currentBlockingTarget = null;

    public bool isWaitingAtIntersection = false;
    public float waitTimer = 0f;
    private bool hasCrossed = false; 
    private bool isRegistered = false;

    // RejoinRoute: 플레이어가 운전하다 내린 뒤, 원래 가던 도로 차선으로 복귀하는 상태 (맨 뒤에 추가해 기존 값을 유지)
    // Abandoned: 플레이어가 도로도 주차장도 아닌 곳에 두고 내린 차. 그 자리에 서 있다가 화면 밖에서 일정 시간이 지나면 사라진다.
    public enum CarState { Drive, WaitIntersection, Turn, EnterPub, Parked, ExitPub, RejoinRoute, Abandoned }
    public CarState currentState = CarState.Drive;
    
    [Header("Pub Parking")]
    public bool isCustomerCar = false;
    [SerializeField, Range(0f, 1f)] private float customerChance = 0.35f; // 스폰된 차가 펍 손님이 될 확률
    [SerializeField] private float pubCorneringSpeed = 3.2f; // 주차장 전용 서행 속도 (기본 3.2f)
    [SerializeField] private float pubRotationSpeed = 10.0f;  // 주차장 부드러운 차체 회전 속도 (Slerp)
    [SerializeField] private float pubEnterTriggerDistance = 5.0f; // 펍 진입을 시작하는 거리

    private int parkingSlotIndex = -1;
    private Transform currentTargetSpot;
    private float parkedTimer = 0f;
    private bool isInitialized = false;
    private Queue<Vector2> parkingPath = new Queue<Vector2>();
    private Vector2 exitLaneDirection = Vector2.left;
    private TurnIntent exitTurnIntent = TurnIntent.Straight;
    private bool hasStoppedAtPubExit = false;
    private float exitStopWaitTimer = 0f;
    private bool isReversingExit = false;
    private bool isWaitingToEnterPub = false;

    // 입차 전용 웨이포인트 경로 추적 변수
    private Queue<Vector2> enterPath = new Queue<Vector2>();
    private bool isEnterTweening = false;    // 마지막 슬롯 트위닝 중 여부
    private float enterTweenTimer = 0f;      // 트위닝 경과 시간
    private float enterTweenDuration = 1.2f; // 트위닝 총 시간 (초)
    private Vector2 tweenStartPos;
    private Quaternion tweenStartRot;

    // 펍 출차(ExitPub) 전용 베지어 제어 변수 (입차에서는 사용 안 함)
    private int pubPhase = 0;
    private float pubBezierT = 0f;
    private float pubBezierLen = 1f;
    private Vector2 pubP0, pubP1, pubP2;
    private float pubExitX = -21f; // 출차 정지선의 x좌표 (출구 통로 x, 또는 탈취 후 내린 위치에 따라 입구 쪽 통로 x)

    [Header("Blinkers")]
    [SerializeField] private SpriteRenderer leftBlinker;
    [SerializeField] private SpriteRenderer rightBlinker;
    private Coroutine blinkerCoroutine;
    private bool hasTriggeredBlinker = false;

    [Header("Honk Settings")]
    public float honkWaitTime = 1.0f;       
    public float honkCooldown = 3.5f;       
    public float honkRadius = 3.5f;         
    public GameObject honkVisualPrefab;     
    public AudioClip honkSound;             

    private float blockageTimer = 0f;
    private float lastHonkTime = -999f;
    private float showHonkVisualTimer = 0f;
    private AudioSource audioSource;

    private Rigidbody2D rb;
    private float currentSpeed = 0f;
    private Vector2 intersectionCenter = new Vector2(0.5f, 0.5f);
    [SerializeField] private float intersectionStopDistance = 4.5f; // 교차로 정지선 거리 (4.5f)

    private float turnProgress = 0f;
    private float estimatedCurveLength = 1f;
    private Vector2 p0, p1, p2;

    private GameObject blinkerLeftObj;
    private GameObject blinkerRightObj;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        // 차는 물리 주기(초당 50번)에 맞춰 움직인다. 화면은 그보다 자주 그려지므로, 보간을 켜지 않으면
        // 움직임이 뚝뚝 끊겨 보인다 (플레이어 캐릭터와 같은 문제, 같은 해결). 보간을 켜면 그 사이를 부드럽게 이어 그린다.
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.spatialBlend = 0f; 
        audioSource.playOnAwake = false;
        audioSource.volume = 1.0f;
        audioSource.mute = false;

        // [Fix #7] 기존에는 차량 한 대가 생성될 때마다 CreateCircleSprite()가 새
        // Texture2D를 만들었고, 차가 파괴돼도 그 텍스처는 해제되지 않아 차량이
        // 스폰/소멸을 반복할수록 메모리가 계속 누적됐음(메모리 누수). 모든 차량이
        // 어차피 똑같은 원형 스프라이트를 쓰므로, 게임 전체에서 딱 한 번만 생성해
        // 공유하는 static 캐시로 변경.
        Sprite circleSprite = GetSharedBlinkerSprite();
        blinkerLeftObj = CreateBlinker("Blinker_Left", circleSprite, new Vector3(-0.5f, 0.8f, 0f));
        blinkerRightObj = CreateBlinker("Blinker_Right", circleSprite, new Vector3(0.5f, 0.8f, 0f));

        leftBlinker = blinkerLeftObj.GetComponent<SpriteRenderer>();
        rightBlinker = blinkerRightObj.GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        StartCoroutine(RadarTickRoutine());
    }

    // [Fix #7] 모든 CarAI 인스턴스가 공유하는 깜빡이 스프라이트 캐시.
    private static Sprite s_sharedBlinkerSprite;

    private static Sprite GetSharedBlinkerSprite()
    {
        if (s_sharedBlinkerSprite == null)
        {
            s_sharedBlinkerSprite = CreateCircleSprite();
        }
        return s_sharedBlinkerSprite;
    }

    private static Sprite CreateCircleSprite()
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
        sr.color = new Color(1f, 0.5f, 0f); 
        sr.sortingOrder = 100; 
        
        blinker.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
        sr.enabled = false;
        
        return blinker;
    }

    public void GiveRightOfWay()
    {
        isWaitingAtIntersection = false;
        hasCrossed = true; 
        hasClearedIntersection = true; // [Sequence Lock 해제]
        
        if (intent != TurnIntent.Straight)
        {
            p0 = transform.position; 
            Vector2 targetDir = GetExitDirection(spawnDirection, intent);

            // 자유 조향 차는 정해진 곡선 위를 미끄러지지 않고, 핸들을 꺾어서 돈다 (펍 손님 차는 예전 방식 유지)
            if (useFreeSteering && !isCustomerCar)
            {
                BeginSteeredTurn(targetDir);
                return;
            }
            
            Vector2 perpAxis = new Vector2(-spawnDirection.y, spawnDirection.x);
            float lateralDist = Vector2.Dot(p0 - intersectionCenter, perpAxis);
            Vector2 targetPerpAxis = new Vector2(-targetDir.y, targetDir.x);
            Vector2 targetLanePoint = intersectionCenter + targetPerpAxis * lateralDist;
            
            if (Mathf.Abs(spawnDirection.x) < 0.1f) p1 = new Vector2(transform.position.x, targetLanePoint.y);
            else p1 = new Vector2(targetLanePoint.x, transform.position.y);
            
            // p2: 목표 차선 정렬 지점 (보정된 정지선 거리에 맞춤)
            p2 = p1 + targetDir * Mathf.Max(3.0f, intersectionStopDistance); 
            
            turnProgress = 0f;
            
            estimatedCurveLength = (Vector2.Distance(p0, p1) + Vector2.Distance(p1, p2)) * 0.85f;
            if (estimatedCurveLength < 0.1f) estimatedCurveLength = 0.1f;
            
            ChangeState(CarState.Turn);
        }
        else
        {
            ChangeState(CarState.Drive);
        }
    }

    private Vector2 GetExitDirection(Vector2 origin, TurnIntent intent)
    {
        if (intent == TurnIntent.TurnRight) return new Vector2(origin.y, -origin.x);
        if (intent == TurnIntent.TurnLeft) return new Vector2(-origin.y, origin.x);
        return origin;
    }

    private void ChangeState(CarState newState)
    {
        currentState = newState;
        if (newState == CarState.WaitIntersection)
        {
            isWaitingAtIntersection = true;
            waitTimer = 0f;
            isRegistered = false;
            currentSpeed = 0f;
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }
        else if (newState == CarState.Parked)
        {
            StopBlinker();
            hasTriggeredBlinker = false;
        }
        else if (newState == CarState.EnterPub || newState == CarState.ExitPub)
        {
            // 주차장 진출입 시 깜빡이 강제 종료 (예외 처리)
            StopBlinker();
            hasTriggeredBlinker = false;
        }
        else if (newState == CarState.Turn)
        {
            // 목표 지점(p2)을 향하는 벡터
            Vector2 toTarget = (p2 - (Vector2)transform.position).normalized;
            // 2D 외적(Cross Product)으로 좌우 회전 판별 (현재 전방 벡터 기준)
            float crossProduct = currentDirection.x * toTarget.y - currentDirection.y * toTarget.x;
            
            if (crossProduct > 0.05f) 
                StartBlinker(TurnIntent.TurnLeft);
            else if (crossProduct < -0.05f) 
                StartBlinker(TurnIntent.TurnRight);
        }
        else if (newState == CarState.Drive)
        {
            // 회전을 마치고 직진으로 복귀할 때 깜빡이 종료
            StopBlinker();
            hasTriggeredBlinker = false;
        }
    }

    void FixedUpdate()
    {
        if (!isInitialized && spawnDirection != Vector2.zero)
        {
            if (Random.value < customerChance)
            {
                if (spawnDirection.x < -0.5f) // East spawn -> heading West
                {
                    intent = TurnIntent.Straight;
                    isCustomerCar = true;
                }
                else if (spawnDirection.x > 0.5f) // West spawn -> heading East
                {
                    intent = TurnIntent.Straight;
                    isCustomerCar = true;
                }
                else if (spawnDirection.y < -0.5f) // North spawn -> heading South
                {
                    intent = TurnIntent.Straight; // 교차로 통과 후 펍에 직진 진입
                    isCustomerCar = true;
                }
                else if (spawnDirection.y > 0.5f) // South spawn -> heading North
                {
                    intent = TurnIntent.TurnLeft; // Turns West onto westbound lane
                    isCustomerCar = true;
                }
            }
            // 성질 급한 차인지 차마다 다르게 정한다 (성질 급한 차는 막혔을 때 덜 기다리고 돌아간다)
            isReckless = Random.value < recklessChance;

            isInitialized = true;
        }

        // 정해진 경로를 따라가는 상태(회전, 주차장 입출차, 손님 차의 직진)에서도 다른 차와 겹치지 않게,
        // 바로 앞에 차나 사람이 있으면 이번 프레임에는 나아가지 않는다. (자유 조향 주행은 자체적으로 확인한다)
        bodyBlocked = UsesFixedPath() && IsBodyBlockedAhead();

        switch (currentState)
        {
            case CarState.Drive: UpdateDrive(); break;
            case CarState.WaitIntersection: UpdateWaitIntersection(); break;
            case CarState.Turn: UpdateTurn(); break;
            case CarState.EnterPub: UpdateEnterPub(); break;
            case CarState.Parked: UpdateParked(); break;
            case CarState.ExitPub: UpdateExitPub(); break;
            case CarState.RejoinRoute: UpdateRejoinRoute(); break;
            case CarState.Abandoned: UpdateAbandoned(); break;
        }

        // 서로 막고 서 있거나 길을 잃고 멈춘 차를 풀어 준다
        UpdateStuckRecovery();

        if (Mathf.Abs(transform.position.x) > 50f || Mathf.Abs(transform.position.y) > 50f)
        {
            if (IntersectionManager.Instance != null)
            {
                IntersectionManager.Instance.NotifyCarCleared(this);
            }
            Destroy(gameObject);
        }
    }

    private IEnumerator RadarTickRoutine()
    {
        var wait = new WaitForSeconds(0.15f);
        while (true)
        {
            if (currentState == CarState.Parked || currentState == CarState.Abandoned
                || currentState == CarState.WaitIntersection || isEnterTweening)
            {
                isPathBlocked = false;
                currentBlockingTarget = null;
                isObstacleDetected = false;
                isLeftRayHit = false;
                isRightRayHit = false;
                yield return wait;
                continue;
            }

            Vector2 moveDir = isReversingExit ? -((Vector2)transform.up) : currentDirection;
            
            // 상태별 적정 레이더 탐지 거리 할당
            float effectiveDist = detectionDistance;
            if (currentState == CarState.Turn)
            {
                effectiveDist = detectionDistance * 0.4f; // 2.0f
            }
            else if (currentState == CarState.EnterPub || currentState == CarState.ExitPub)
            {
                effectiveDist = isReversingExit ? 2.0f : detectionDistance * 0.5f; // 2.5f
            }

            currentEffectiveRadarDist = effectiveDist;

            bool shouldStop = false;
            Collider2D blockingTarget = null;
            float minDistance = float.MaxValue;
            
            Vector2 origin = (Vector2)transform.position + moveDir * rayForwardOffset;
            Vector2 perp = new Vector2(-moveDir.y, moveDir.x);
            Vector2 leftRayOrigin = origin - perp * raySideOffset;
            Vector2 rightRayOrigin = origin + perp * raySideOffset;

            // 1. 부채꼴(Cone) 탐지
            Collider2D[] hits = Physics2D.OverlapCircleAll(origin, effectiveDist);
            float halfAngle = radarConeAngle / 2f;
            
            foreach (var hit in hits)
            {
                float dist;
                if (CheckValidObstacle(hit, transform.position, out dist))
                {
                    Vector2 toTarget = ((Vector2)hit.transform.position - (Vector2)transform.position);
                    if (dist > 0.8f)
                    {
                        float angle = Vector2.Angle(moveDir, toTarget);
                        if (angle > halfAngle) continue;
                    }

                    shouldStop = true;
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        blockingTarget = hit;
                    }
                }
            }

            // 2. 좌측 모서리 끝 직선 레이더 (RaycastAll로 자기 자신 콜라이더 관통 후 장애물 탐지)
            isLeftRayHit = false;
            RaycastHit2D[] leftHits = Physics2D.RaycastAll(leftRayOrigin, moveDir, effectiveDist);
            foreach (var hit in leftHits)
            {
                float leftDist;
                if (CheckValidObstacle(hit.collider, leftRayOrigin, out leftDist))
                {
                    shouldStop = true;
                    isLeftRayHit = true;
                    if (leftDist < minDistance)
                    {
                        minDistance = leftDist;
                        blockingTarget = hit.collider;
                    }
                    break;
                }
            }

            // 3. 우측 모서리 끝 직선 레이더 (RaycastAll로 자기 자신 콜라이더 관통 후 장애물 탐지)
            isRightRayHit = false;
            RaycastHit2D[] rightHits = Physics2D.RaycastAll(rightRayOrigin, moveDir, effectiveDist);
            foreach (var hit in rightHits)
            {
                float rightDist;
                if (CheckValidObstacle(hit.collider, rightRayOrigin, out rightDist))
                {
                    shouldStop = true;
                    isRightRayHit = true;
                    if (rightDist < minDistance)
                    {
                        minDistance = rightDist;
                        blockingTarget = hit.collider;
                    }
                    break;
                }
            }

            isPathBlocked = shouldStop;
            currentBlockingTarget = blockingTarget;
            isObstacleDetected = shouldStop;

            yield return wait;
        }
    }

    private bool CheckValidObstacle(Collider2D hit, Vector2 fromPos, out float distance)
    {
        distance = float.MaxValue;
        if (hit == null || hit.gameObject == gameObject || hit.isTrigger) return false;

        CarAI otherCar = hit.GetComponent<CarAI>();
        if (otherCar != null)
        {
            // 고착을 풀기 위해 잠깐 무시하는 차 (사람은 절대 무시하지 않는다)
            if (Time.time < ignoreAllCarsUntil) return false;
            if (hit == ignoredObstacle && Time.time < ignoreObstacleUntil) return false;

            if (otherCar.isWaitingAtIntersection && otherCar.currentDirection != this.currentDirection)
                return false;
            if (otherCar.currentState == CarState.Parked)
                return false;
            
            distance = Vector2.Distance(fromPos, hit.transform.position);
            return true;
        }

        if (hit.CompareTag("Player") || hit.CompareTag("NPC"))
        {
            distance = Vector2.Distance(fromPos, hit.transform.position);
            return true;
        }

        return false;
    }

    private void UpdateRadarAndSpeed(float maxTargetSpeed)
    {
        // 차체가 바로 앞의 차/사람과 겹치게 되는 상황이면 그 자리에서 선다 (서서히 줄이면 겹쳐 버린다)
        if (bodyBlocked)
        {
            currentSpeed = 0f;
            CheckAndPlayHonk(true, currentBlockingTarget);
            return;
        }

        float targetSpeed = isPathBlocked ? 0f : maxTargetSpeed;
        float accel = (targetSpeed < currentSpeed) ? (isPathBlocked ? deceleration : acceleration * 2f) : acceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.fixedDeltaTime);
        
        CheckAndPlayHonk(isPathBlocked, currentBlockingTarget);
    }

    private void CheckAndPlayHonk(bool isBlocked, Collider2D blockingTarget)
    {
        // 주차 상태(Parked)에서는 절대 클락션을 울리지 않도록 강력 예외 처리
        if (currentState == CarState.Parked || currentState == CarState.Abandoned)
        {
            blockageTimer = 0f;
            return;
        }

        if (currentSpeed <= 0.1f && isBlocked)
        {
            blockageTimer += Time.fixedDeltaTime;
            if (blockageTimer >= honkWaitTime && Time.time >= lastHonkTime + honkCooldown)
            {
                PlayHonk(blockingTarget);
                lastHonkTime = Time.time;
                blockageTimer = 0f;
            }
        }
        else
        {
            blockageTimer = 0f;
        }
    }

    private void UpdateDrive()
    {
        CheckPubEntrance();

        if (isWaitingToEnterPub)
        {
            currentSpeed = 0f;
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toCenter = intersectionCenter - (Vector2)transform.position;
        float forwardDistToCenter = Vector2.Dot(toCenter, currentDirection);

        // 교차로 접근 시 깜빡이 켜기 (정지선 전방 2.5m 전)
        if (!hasCrossed && forwardDistToCenter > 0f && forwardDistToCenter <= intersectionStopDistance + 1.25f + 2.5f && !hasTriggeredBlinker)
        {
            StartBlinker(intent);
            hasTriggeredBlinker = true;
        }

        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        // 정지선 도달 (차량 앞범퍼가 정지선에 닿았을 때 확실히 정지 대기 상태로 전환)
        if (!hasCrossed && forwardDistToCenter > 0f && forwardDistToCenter <= intersectionStopDistance + 1.25f)
        {
            ChangeState(CarState.WaitIntersection);
            return;
        }

        // 정지선 접근 시 자연스러운 감속
        float maxSpeed = normalSpeed;
        if (!hasCrossed && forwardDistToCenter > 0f && forwardDistToCenter <= intersectionStopDistance + 1.25f + 3.0f)
        {
            float ratio = Mathf.Clamp01((forwardDistToCenter - (intersectionStopDistance + 1.25f)) / 3.0f);
            maxSpeed = Mathf.Lerp(1.5f, normalSpeed, ratio);
        }

        // 자유 조향: 핸들을 꺾어 움직이고, 막히면 돌아간다 (펍 손님 차는 주차장 진입이 정확해야 해서 예전 방식 유지)
        if (useFreeSteering && !isCustomerCar)
        {
            SteerDrive(maxSpeed);
            return;
        }

        UpdateRadarAndSpeed(maxSpeed);
        rb.linearVelocity = currentDirection * currentSpeed;
    }

    private void UpdateWaitIntersection()
    {
        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        if (!isRegistered)
        {
            if (IntersectionManager.Instance != null)
            {
                IntersectionManager.Instance.RegisterCar(this);
                isRegistered = true;
            }
        }

        waitTimer += Time.fixedDeltaTime;
        currentSpeed = 0f;
        rb.linearVelocity = Vector2.zero;
    }

    private void UpdateTurn()
    {
        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        UpdateRadarAndSpeed(normalSpeed * 0.8f);

        if (currentSpeed > 0.01f)
        {
            turnProgress += (currentSpeed * Time.fixedDeltaTime) / estimatedCurveLength;
            
            if (turnProgress >= 1.0f)
            {
                turnProgress = 1.0f;
                currentDirection = GetExitDirection(spawnDirection, intent);
                float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, rotAngle - 90f);
                
                StopBlinker();
                hasTriggeredBlinker = false;
                ChangeState(CarState.Drive);
            }
            else
            {
                float u = 1f - turnProgress;
                Vector2 newPos = (u * u * p0) + (2f * u * turnProgress * p1) + (turnProgress * turnProgress * p2);
                
                Vector2 tangent = 2f * u * (p1 - p0) + 2f * turnProgress * (p2 - p1);
                if (tangent.sqrMagnitude > 0.01f)
                {
                    currentDirection = tangent.normalized;
                }
                
                rb.MovePosition(newPos);
                
                float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                Quaternion targetRot = Quaternion.Euler(0, 0, rotAngle - 90f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 250f * Time.fixedDeltaTime);
            }
        }
        else
        {
            rb.linearVelocity = Vector2.zero; 
        }
    }

    // 북쪽 진입 차량의 교차로 통과 순서 보장을 위한 시퀀스 락
    private bool hasClearedIntersection = false;

    private void CheckPubEntrance()
    {
        if (isCustomerCar && PubParkingManager.Instance != null && PubParkingManager.Instance.entranceNode != null)
        {
            // 만약 차량이 북쪽에서 스폰되었는데 교차로를 아직 통과하지 않았다면 펍 진입 무조건 보류
            if (spawnDirection.y < -0.5f && !hasClearedIntersection)
            {
                return;
            }

            // 스탑 사인(교차로) 관련 상태일 경우 펍 진입 보류 (우선순위 조정)
            bool isWaitingAtStopSign = false;
            
            if (currentState == CarState.WaitIntersection || isWaitingAtIntersection)
            {
                isWaitingAtStopSign = true;
            }
            else if (!hasCrossed)
            {
                Vector2 toCenter = intersectionCenter - (Vector2)transform.position;
                float forwardDistToCenter = Vector2.Dot(toCenter, currentDirection);
                
                if (forwardDistToCenter > 0f && forwardDistToCenter <= intersectionStopDistance + 1.25f + 3.0f)
                {
                    isWaitingAtStopSign = true;
                }
            }

            if (isWaitingAtStopSign) return;

            float pubX = PubParkingManager.Instance.entranceNode.position.x;
            float pubY = PubParkingManager.Instance.entranceNode.position.y;

            bool isWestboundHeadingToPub = currentDirection.x < -0.5f && transform.position.x > pubX - 0.5f;
            bool isEastboundHeadingToPub = currentDirection.x > 0.5f  && transform.position.x < pubX + 0.5f;
            // 북쪽 차량은 스탑 사인 대기 후 펍 진입을 해야하므로, 이미 펍 Y좌표를 조금 지났더라도(pubY - 10.0f) 진입을 허용합니다.
            bool isSouthboundHeadingToPub = currentDirection.y < -0.5f && transform.position.y > pubY - 10.0f;

            if (isWestboundHeadingToPub || isEastboundHeadingToPub || isSouthboundHeadingToPub)
            {
                float distToEntrance;
                if (isSouthboundHeadingToPub)
                    distToEntrance = Mathf.Abs(transform.position.y - pubY);
                else if (isWestboundHeadingToPub)
                    distToEntrance = Mathf.Abs(transform.position.x - pubX);
                else
                    distToEntrance = Mathf.Abs(pubX - transform.position.x);

                if (distToEntrance <= 3.0f && !hasTriggeredBlinker)
                {
                    TurnIntent intent = TurnIntent.Straight;
                    if (isWestboundHeadingToPub) intent = TurnIntent.TurnRight;
                    else if (isEastboundHeadingToPub) intent = TurnIntent.TurnLeft;
                    
                    StartBlinker(intent);
                    hasTriggeredBlinker = true;
                }

                float triggerThreshold = isSouthboundHeadingToPub ? pubEnterTriggerDistance + 5.0f : pubEnterTriggerDistance;

                if (distToEntrance <= triggerThreshold)
                {
                    if (isEastboundHeadingToPub && !IsPubEntranceClearToTurnLeft())
                    {
                        isWaitingToEnterPub = true;
                        return;
                    }
                    isWaitingToEnterPub = false;

                    Transform spot;
                    int idx;
                    if (PubParkingManager.Instance.TryReserveSlot(out spot, out idx))
                    {
                        parkingSlotIndex  = idx;
                        currentTargetSpot = spot;

                        // 차량 위치와 2D 기준 정확한 전방 방향(transform.up)을 넘겨 진입 궤적 수신
                        enterPath = PubParkingManager.Instance.GetEnterPath(transform.position, transform.up, spot);
                        isEnterTweening = false;
                        enterTweenTimer  = 0f;

                        ChangeState(CarState.EnterPub);
                    }
                    else
                    {
                        isCustomerCar = false;
                        StopBlinker();
                        hasTriggeredBlinker = false;
                    }
                }
            }
        }
    }

    private bool IsPubEntranceClearToTurnLeft()
    {
        if (PubParkingManager.Instance == null || PubParkingManager.Instance.entranceNode == null) return true;
        
        float pubX = PubParkingManager.Instance.entranceNode.position.x;
        float scanDistance = 12.0f; 

        // 서행 차선 (y = 1.75f, 동쪽 -> 서쪽 진행) 스캔
        Vector2 westboundScanCenter = new Vector2(pubX + (scanDistance * 0.5f), 1.75f);
        Vector2 westboundScanSize = new Vector2(scanDistance + 2f, 2.5f);
        Collider2D[] westHits = Physics2D.OverlapBoxAll(westboundScanCenter, westboundScanSize, 0f);

        foreach (var hit in westHits)
        {
            if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
            {
                CarAI car = hit.GetComponent<CarAI>();
                if (car != null && (car.currentState == CarState.Drive || car.currentState == CarState.Turn))
                {
                    if (car.currentDirection.x < -0.3f)
                    {
                        return false;
                    }
                }
            }
        }

        Collider2D[] junctionHits = Physics2D.OverlapBoxAll(new Vector2(pubX, 1.75f), new Vector2(4.0f, 2.5f), 0f);
        foreach (var hit in junctionHits)
        {
            if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
            {
                CarAI car = hit.GetComponent<CarAI>();
                if (car != null && car.currentState == CarState.Drive)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void UpdateEnterPub()
    {
        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        // ── 최종 슬롯 트위닝 구간 (마지막 웨이포인트 = 슬롯에 자연스럽게 흡착) ──────────
        if (isEnterTweening)
        {
            enterTweenTimer += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(enterTweenTimer / enterTweenDuration);
            float easedT = t * t * (3f - 2f * t); // Smoothstep easing

            rb.MovePosition(Vector2.Lerp(tweenStartPos, currentTargetSpot.position, easedT));
            transform.rotation = Quaternion.Lerp(tweenStartRot, currentTargetSpot.rotation, easedT);

            if (t >= 1f)
            {
                // 트위닝 완료 → 완벽하게 슬롯에 스냅
                rb.MovePosition(currentTargetSpot.position);
                transform.rotation = currentTargetSpot.rotation;
                currentDirection   = transform.up;
                if (rb != null) rb.linearVelocity = Vector2.zero;

                PubParkingManager.Instance.OccupySlot(parkingSlotIndex);
                StopBlinker();
                hasTriggeredBlinker = false;
                isEnterTweening = false;

                ChangeState(CarState.Parked);
                parkedTimer = Random.Range(10f, 20f);
            }
            return;
        }

        // ── 웨이포인트 큐 추적 (Dumb Path Following) ────────────────────────────────
        if (enterPath.Count == 0)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 target  = enterPath.Peek();
        Vector2 toTarget = target - (Vector2)transform.position;
        float dist = toTarget.magnitude;

        // 도달 판정 (마지막 웨이포인트(슬롯) 직전 노드는 0.2f, 중간 노드는 0.3f)
        float arrivalThreshold = (enterPath.Count == 1) ? 0.5f : 0.3f;

        if (dist <= arrivalThreshold)
        {
            enterPath.Dequeue();

            // 깜빡이: 입구 첫 웨이포인트 통과 시 소등
            if (hasTriggeredBlinker && enterPath.Count > 0)
            {
                StopBlinker();
                hasTriggeredBlinker = false;
            }

            // 마지막 웨이포인트(= 최종 슬롯)에 충분히 가까워졌을 때 트위닝 시작
            if (enterPath.Count == 0 && currentTargetSpot != null)
            {
                tweenStartPos   = transform.position;
                tweenStartRot   = transform.rotation;
                enterTweenTimer = 0f;
                isEnterTweening = true;
                currentSpeed    = 0f;
                if (rb != null) rb.linearVelocity = Vector2.zero;
                return;
            }

            if (enterPath.Count == 0)
            {
                if (rb != null) rb.linearVelocity = Vector2.zero;
                return;
            }

            target   = enterPath.Peek();
            toTarget = target - (Vector2)transform.position;
        }

        // 레이더 기반 속도 제어 (마지막 슬롯 진입 전까지만 적용)
        UpdateRadarAndSpeed(pubCorneringSpeed);

        if (currentSpeed <= 0.01f)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        // 조향(Steering): 목표 방향으로 Slerp 회전
        if (toTarget.sqrMagnitude > 0.0001f)
        {
            currentDirection = toTarget.normalized;
            float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
            Quaternion targetRotation = Quaternion.Euler(0, 0, rotAngle - 90f);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * pubRotationSpeed);
        }

        // MoveTowards 이동
        Vector2 nextPos = Vector2.MoveTowards(transform.position, target, currentSpeed * Time.fixedDeltaTime);
        rb.MovePosition(nextPos);
    }

    private void UpdateParked()
    {
        if (rb != null) rb.linearVelocity = Vector2.zero;
        parkedTimer -= Time.fixedDeltaTime;
        if (parkedTimer <= 0f)
        {
            if (PubParkingManager.Instance == null)
            {
                Destroy(gameObject);
                return;
            }

            PubParkingManager.Instance.ReleaseSlot(parkingSlotIndex);

            if (PubParkingManager.Instance.exitNode != null)
            {
                // 주차칸 → 레인 → 출구 통로 → 정지선. 다른 주차칸을 밟지 않는 경로는 PubParkingManager가 만든다.
                BeginPubExit(PubParkingManager.Instance.GetExitPath(parkingSlotIndex), PubParkingManager.Instance.exitNode.position.x);
            }
            else
            {
                ChangeState(CarState.Drive);
            }
        }
    }

    /// <summary>
    /// 주차장 출차(ExitPub)를 시작한다. path는 정지선(마지막 점, y=4.5)까지의 주차장 내부 경로,
    /// stopX는 정지선의 x좌표(출구 통로 x). 주차 중 출차와 "탈취 후 주차장에서 내림" 모두 이 함수를 쓴다.
    /// </summary>
    private void BeginPubExit(List<Vector2> path, float stopX)
    {
        float exitX = stopX;

        // ── Phase 1: 내부 이동 (현재 위치 → 레인 → 출구 통로 → 정지선) ──────
        parkingPath.Clear();
        foreach (Vector2 p in path)
            parkingPath.Enqueue(p);

        hasStoppedAtPubExit = false;
        exitStopWaitTimer = 0.5f;
        pubExitX = exitX;

        // ── Phase 2 베지어 제어점 미리 계산 ──────────────────────────────────
        // P0: 정지선 (4.5f) - 베지어 시작점
        // P1: 코너 모서리 (exitX, 도로 차선 y)
        // P2: 본선 차선 합류 완료 지점 (차선 방향으로 3.5f 전진)
        bool turnLeft = Random.value > 0.5f;
        if (turnLeft)
        {
            exitTurnIntent = TurnIntent.TurnLeft;
            exitLaneDirection = Vector2.right;
            // 동행 차선 y = -0.75f 로 좌회전
            pubP0 = new Vector2(exitX, 4.5f);
            pubP1 = new Vector2(exitX, -0.75f);         // 직각 코너 모서리
            pubP2 = new Vector2(exitX + 3.5f, -0.75f);  // 차선 합류 완료
        }
        else
        {
            exitTurnIntent = TurnIntent.TurnRight;
            exitLaneDirection = Vector2.left;
            // 서행 차선 y = 1.75f 로 우회전
            pubP0 = new Vector2(exitX, 4.5f);
            pubP1 = new Vector2(exitX, 1.75f);          // 직각 코너 모서리
            pubP2 = new Vector2(exitX - 3.5f, 1.75f);   // 차선 합류 완료
        }
        pubBezierLen = (Vector2.Distance(pubP0, pubP1) + Vector2.Distance(pubP1, pubP2)) * 0.85f;
        if (pubBezierLen < 0.1f) pubBezierLen = 0.1f;
        pubBezierT = 0f;
        pubPhase = 1; // Phase 1 = 내부 직진 (ExitPub에서 pubPhase 1=직진, 2=베지어)

        // [Fix #4] isCustomerCar가 true로 남아있으면 UpdateDrive()에서 매 프레임
        // 호출되는 CheckPubEntrance()가 이 차량을 여전히 "손님 차"로 취급해서,
        // 출차 직후 도로에 합류한 차가 다시 같은 펍 입구 판정에 걸려 재입차하는
        // 루프가 생길 수 있었음. 출차를 시작하는 시점에 손님 플래그를 꺼서
        // 다시는 CheckPubEntrance 로직을 타지 않도록 함.
        isCustomerCar = false;

        hasTriggeredBlinker = false;
        ChangeState(CarState.ExitPub);
    }

    private void UpdateExitPub()
    {
        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        // 도로 진입 지점 접근 시 깜빡이 작동
        if (transform.position.y <= 6.0f && !hasTriggeredBlinker)
        {
            StartBlinker(exitTurnIntent);
            hasTriggeredBlinker = true;
        }

        // ── Phase 1: 내부 직진 탈출 (슬롯 → ExitNode → 정지선) ─────────────────────
        if (pubPhase == 1)
        {
            if (parkingPath.Count > 0)
            {
                Vector2 targetPos = parkingPath.Peek();
                Vector2 toTarget  = targetPos - (Vector2)transform.position;
                float dist = toTarget.magnitude;

                // 정지선(y = 4.5f) 도달 시 정지 및 안전 검사
                bool isAtStopLine = !hasStoppedAtPubExit && Mathf.Abs(targetPos.y - 4.5f) < 0.1f;
                if (isAtStopLine && dist <= 0.15f)
                {
                    currentSpeed = 0f;
                    if (rb != null) rb.linearVelocity = Vector2.zero;

                    if (exitStopWaitTimer > 0f)
                    {
                        exitStopWaitTimer -= Time.fixedDeltaTime;
                        return;
                    }

                    if (!IsPubExitClearToMerge(exitTurnIntent))
                        return;

                    // 정지선 통과 허가 → Phase 2(베지어 코너링) 시작
                    hasStoppedAtPubExit = true;
                    parkingPath.Dequeue();
                    pubBezierT = 0f; // 리셋(미리 계산은 UpdateParked에서 완료)
                    pubPhase = 2;
                    return;
                }
                else if (dist <= 0.12f)
                {
                    parkingPath.Dequeue();
                    if (parkingPath.Count > 0)
                    {
                        targetPos = parkingPath.Peek();
                        toTarget  = targetPos - (Vector2)transform.position;
                    }
                }

                UpdateRadarAndSpeed(pubCorneringSpeed);

                if (currentSpeed <= 0.01f)
                {
                    if (rb != null) rb.linearVelocity = Vector2.zero;
                    return;
                }

                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    currentDirection = toTarget.normalized;
                    float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                    Quaternion targetRotation = Quaternion.Euler(0, 0, rotAngle - 90f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * pubRotationSpeed);
                }

                Vector2 nextPos = Vector2.MoveTowards(transform.position, targetPos, currentSpeed * Time.fixedDeltaTime);
                rb.MovePosition(nextPos);
            }
            else
            {
                if (rb != null) rb.linearVelocity = Vector2.zero;
            }
            return;
        }

        // ── Phase 2: 베지어 코너링 합류 (정지선 → 본선 도로) ──────────────────────
        if (pubPhase == 2)
        {
            float preBrakeRatio = Mathf.Clamp01(pubBezierT / 0.3f);
            float maxSpeed = Mathf.Lerp(pubCorneringSpeed * 0.5f, pubCorneringSpeed, preBrakeRatio);
            UpdateRadarAndSpeed(maxSpeed);

            if (currentSpeed <= 0.01f)
            {
                if (rb != null) rb.linearVelocity = Vector2.zero;
                return;
            }

            pubBezierT += (currentSpeed * Time.fixedDeltaTime) / pubBezierLen;

            if (pubBezierT >= 1.0f)
            {
                pubBezierT = 1.0f;
                rb.MovePosition(pubP2);

                // 합류 완료 → Drive 상태로 복귀
                currentDirection = exitLaneDirection;
                float finalAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, finalAngle - 90f);
                if (rb != null) rb.linearVelocity = currentDirection * currentSpeed;

                StopBlinker();
                hasTriggeredBlinker = false;

                // [Fix #3 재수정] hasCrossed는 GiveRightOfWay()에서 한 번 true가 되면
                // 다시는 false로 돌아오지 않는 필드다. 그런데 펍에 들어가는 손님 차는
                // CheckPubEntrance()가 "실제 교차로를 먼저 통과해야만" 입차를 허용하므로,
                // 펍에 들어가기 전 이미 GiveRightOfWay()를 거쳐 hasCrossed = true가
                // 찍혀 있는 상태다. 이전 수정(주차 후 출차 시 true를 "다시" 강제하던
                // 코드 제거)만으로는 이 기존 true 값이 그대로 남아있어서, 출차 후
                // 본선에 합류한 뒤에도 실제 교차로에 재접근할 때 정지선을 계속
                // 무시하는 문제가 그대로 남아 있었음(사용자 재현 확인).
                // 본선 합류가 끝나는 이 시점에 hasCrossed를 명시적으로 false로
                // 리셋해서, 이 차량이 앞으로 마주칠 교차로에 대해서는 다른 차와
                // 동일하게 정지선/대기열 로직을 다시 타도록 한다.
                hasCrossed = false;

                // [Fix #3-2] hasCrossed만 리셋하니 이번엔 다른 버그가 드러남:
                // 이 차가 나중에 실제 교차로에서 다시 대기하다 GiveRightOfWay()가
                // 호출되면, intent/spawnDirection이 "펍에 들어가기 전" 상태(예:
                // 남쪽에서 스폰해 좌회전했던 값)로 그대로 남아있어서, 그 옛
                // spawnDirection을 기준으로 회전 커브(p0/p1/p2)를 계산해버림.
                // 현재 위치·방향과 전혀 안 맞는 좌표가 나와 차가 잔디밭까지
                // 날아가 버리는(U턴처럼 보이는) 문제로 이어짐(사용자 재현 확인).
                // 출차 후에는 이 지점을 새로운 "직진 기준"으로 삼아, intent를
                // Straight로 리셋하고 spawnDirection을 현재 진행 방향으로
                // 갱신해서 GiveRightOfWay()가 항상 정상적인 직진 재개 분기만
                // 타도록 한다(펍 출차 차량에 대해 실제 교차로에서의 추가 회전은
                // 설계상 정의돼 있지 않으므로 직진이 안전한 기본값).
                intent = TurnIntent.Straight;
                spawnDirection = currentDirection;

                pubPhase = 0;
                ChangeState(CarState.Drive);
                return;
            }

            float u = 1f - pubBezierT;
            Vector2 newPos = (u * u * pubP0) + (2f * u * pubBezierT * pubP1) + (pubBezierT * pubBezierT * pubP2);

            Vector2 tangent = 2f * u * (pubP1 - pubP0) + 2f * pubBezierT * (pubP2 - pubP1);
            if (tangent.sqrMagnitude > 0.01f)
                currentDirection = tangent.normalized;

            rb.MovePosition(newPos);

            // UpdateTurn 과 100% 동일한 회전 처리
            float rotAngle2 = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
            Quaternion targetRot = Quaternion.Euler(0, 0, rotAngle2 - 90f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, 250f * Time.fixedDeltaTime);
        }
    }

    private bool IsPubExitClearToMerge(TurnIntent exitIntent)
    {
        float exitX = pubExitX;

        float scanDistance = 12.0f; // 본선 도로 접근 차량 감지 거리 (12m)

        // 1. 서행 차선 (y = 1.75f, 동쪽 -> 서쪽 진행) 스캔
        // 서행 차량은 x > exitX (동쪽)에서 서쪽(Vector2.left)으로 다가옴
        Vector2 westboundScanCenter = new Vector2(exitX + (scanDistance * 0.5f), 1.75f);
        Vector2 westboundScanSize = new Vector2(scanDistance + 2f, 2.5f);
        Collider2D[] westHits = Physics2D.OverlapBoxAll(westboundScanCenter, westboundScanSize, 0f);

        foreach (var hit in westHits)
        {
            if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
            {
                CarAI car = hit.GetComponent<CarAI>();
                if (car != null && (car.currentState == CarState.Drive || car.currentState == CarState.Turn))
                {
                    // 서쪽으로 진행 중인 차량이 다가오고 있다면 대기
                    if (car.currentDirection.x < -0.3f)
                    {
                        return false;
                    }
                }
            }
        }

        // 출구 바로 앞 합류 구역에 차량이 걸쳐있는지 확인 (서쪽/동쪽 공통)
        Collider2D[] junctionHits = Physics2D.OverlapBoxAll(new Vector2(exitX, 1.75f), new Vector2(4.0f, 2.5f), 0f);
        foreach (var hit in junctionHits)
        {
            if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
            {
                CarAI car = hit.GetComponent<CarAI>();
                if (car != null && car.currentState == CarState.Drive)
                {
                    return false;
                }
            }
        }

        // 2. 동쪽으로 진행(좌회전)하는 경우 -> 동행 차선 (y = -0.75f, 서쪽 -> 동쪽 진행)도 추가 스캔 (양쪽 차선 모두 검사)
        if (exitIntent == TurnIntent.TurnLeft)
        {
            // 동행 차량은 x < exitX (서쪽)에서 동쪽(Vector2.right)으로 다가옴
            Vector2 eastboundScanCenter = new Vector2(exitX - (scanDistance * 0.5f), -0.75f);
            Vector2 eastboundScanSize = new Vector2(scanDistance + 2f, 2.5f);
            Collider2D[] eastHits = Physics2D.OverlapBoxAll(eastboundScanCenter, eastboundScanSize, 0f);

            foreach (var hit in eastHits)
            {
                if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
                {
                    CarAI car = hit.GetComponent<CarAI>();
                    if (car != null && (car.currentState == CarState.Drive || car.currentState == CarState.Turn))
                    {
                        // 동쪽으로 진행 중인 차량이 다가오고 있다면 대기
                        if (car.currentDirection.x > 0.3f)
                        {
                            return false;
                        }
                    }
                }
            }

            // 동행 차선 진입 지점 앞 구역에 차량이 걸쳐있는지 확인
            Collider2D[] eastJunctionHits = Physics2D.OverlapBoxAll(new Vector2(exitX, -0.75f), new Vector2(4.0f, 2.5f), 0f);
            foreach (var hit in eastJunctionHits)
            {
                if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
                {
                    CarAI car = hit.GetComponent<CarAI>();
                    if (car != null && car.currentState == CarState.Drive)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// 플레이어가 이 차를 탈취해 직접 운전하기 시작할 때 호출한다.
    /// AI 상태(주차칸 예약, 교차로 대기열, 깜빡이 등)를 정리하고 AI를 끈다.
    /// 이후 이동은 PlayerCarDriver가 담당한다.
    /// </summary>
    public void BeginPlayerControl()
    {
        CaptureRoute();

        // 입차 중이거나 주차 중이던 차면 칸을 비워준다 (출차 중이면 이미 비워졌으므로 건드리지 않음)
        if ((currentState == CarState.EnterPub || currentState == CarState.Parked)
            && PubParkingManager.Instance != null && parkingSlotIndex >= 0)
        {
            PubParkingManager.Instance.ReleaseSlot(parkingSlotIndex);
        }
        parkingSlotIndex = -1;

        if (IntersectionManager.Instance != null) IntersectionManager.Instance.UnregisterCar(this);

        isWaitingAtIntersection = false;
        isWaitingToEnterPub = false;
        isCustomerCar = false;
        isEnterTweening = false;
        hasTriggeredBlinker = false;
        StopBlinker();

        // 다른 AI 차량의 레이더가 이 차를 "움직이는 장애물"로 인식하도록 Drive 상태로 둔다
        currentState = CarState.Drive;
        currentSpeed = 0f;

        StopAllCoroutines();
        enabled = false;
    }

    // ── 탈취 후 원래 경로 복귀용 스냅샷 ──
    private Vector2 resumeRouteDir = Vector2.up;  // 원래 가던 도로 방향 (축 정렬)
    private bool resumeKeepIntent = true;         // true면 교차로 의도(직진/좌/우회전)를 그대로 이어감
    private bool resumeWasCustomer = false;

    /// <summary>탈취되는 순간의 상태에서 "원래 가려던 도로 방향"과 의도를 기록한다.</summary>
    private void CaptureRoute()
    {
        // 이미 복귀 중이던 차를 다시 타는 경우엔 기존 기록을 그대로 쓴다
        if (currentState == CarState.RejoinRoute || currentState == CarState.Abandoned) return;

        resumeWasCustomer = isCustomerCar;
        switch (currentState)
        {
            case CarState.Drive:
            case CarState.WaitIntersection:
                resumeRouteDir = SnapToAxis(currentDirection);
                resumeKeepIntent = true;
                break;
            case CarState.Turn:
                // 회전 도중이면 회전이 끝났을 때 향하게 될 방향
                resumeRouteDir = SnapToAxis(GetExitDirection(spawnDirection, intent));
                resumeKeepIntent = false;
                break;
            case CarState.ExitPub:
                resumeRouteDir = SnapToAxis(exitLaneDirection);
                resumeKeepIntent = false;
                break;
            default: // EnterPub, Parked: 도로 위 경로가 없던 상태 → 서/동 중 한쪽으로 빠져나감
                resumeRouteDir = Random.value > 0.5f ? Vector2.left : Vector2.right;
                resumeKeepIntent = false;
                resumeWasCustomer = false;
                break;
        }
    }

    private static Vector2 SnapToAxis(Vector2 v)
    {
        if (Mathf.Abs(v.x) >= Mathf.Abs(v.y)) return new Vector2(Mathf.Sign(v.x), 0f);
        return new Vector2(0f, Mathf.Sign(v.y));
    }

    /// <summary>
    /// 플레이어가 차에서 내렸을 때 호출. AI를 다시 켜고, 원래 가던 방향의 도로 차선으로 복귀시킨 뒤
    /// 평소처럼 주행(교차로 정지/회전, 펍 진입 등)을 이어가게 한다.
    /// </summary>
    /// <summary>플레이어가 모는 동안: 다른 차들이 이 차의 진행 방향을 참고하므로 갱신해 둔다.</summary>
    public void OnPlayerDriving(Vector2 forward, float speed)
    {
        currentDirection = forward;
    }

    public void EndPlayerControl()
    {
        enabled = true;

        isCustomerCar = resumeWasCustomer;
        isWaitingAtIntersection = false;
        isRegistered = false;
        waitTimer = 0f;
        hasTriggeredBlinker = false;

        currentSpeed = 0f;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        StartCoroutine(RadarTickRoutine());

        // 주차장 안(진입로/출구 통로 포함)에서 내렸다면, 도로로 가로질러 가지 않고
        // 주차 차량의 출차와 똑같이 레인과 출구 통로를 따라 정지선까지 나간 뒤 도로에 합류한다.
        List<Vector2> lotPath;
        float stopX;
        if (PubParkingManager.Instance != null
            && PubParkingManager.Instance.TryGetLotExitPath(transform.position, out lotPath, out stopX))
        {
            ApplyResumeIntent();
            currentDirection = transform.up;
            BeginPubExit(lotPath, stopX);
            return;
        }

        // 도로 위(또는 바로 옆)에서 내렸고 차선까지 가는 길이 막혀 있지 않을 때만 차선으로 복귀한다.
        // 그 밖의 곳(건물 옆, 밭 등)에서는 건물을 뚫고 가지 않도록 그 자리에 세워 둔다.
        if (TryPickRejoinRoad())
        {
            ApplyResumeIntent();
            ChangeState(CarState.RejoinRoute);
        }
        else
        {
            BecomeAbandoned();
        }
    }

    // 의도했던 회전을 이미 마쳤거나 주차장 출신이면, 현재 진행 방향을 새 직진 기준으로 삼는다
    // (CarAI 출차 후 합류 때 [Fix #3-2]와 같은 이유)
    private void ApplyResumeIntent()
    {
        if (resumeKeepIntent) return;

        intent = TurnIntent.Straight;
        spawnDirection = resumeRouteDir;
        hasCrossed = false;
    }

    // ── 차의 성격 ──
    [Header("Personality")]
    [Tooltip("차가 성질 급한 차로 정해질 확률. 성질 급한 차는 막혔을 때 절반만 기다리고 돌아간다")]
    [SerializeField, Range(0f, 1f)] private float recklessChance = 0.4f;

    private bool isReckless;

    // ── 자유 조향 주행 (핸들을 꺾어 움직이고, 막히면 빈 길을 찾아간다) ──
    [Header("Free Steering (빈 길을 찾아 돌아가기)")]
    [Tooltip("켜면 도로 주행 중인 차가 겹치지 않고, 막히면 잔디를 밟아서라도 돌아간다. 끄면 예전처럼 차선 위에서만 움직인다")]
    [SerializeField] private bool useFreeSteering = true;
    [Tooltip("앞차가 서 있을 때 이 시간(초)을 기다린 뒤에 돌아가기 시작한다 (차마다 이 범위에서 무작위). 성질 급한 차는 절반만 기다린다")]
    [SerializeField] private Vector2 avoidPatienceRange = new Vector2(4f, 9f);
    [Tooltip("움직이지 않는 장애물(버려진 차, 건물, 사람)은 이 시간(초)만 기다리고 돌아간다")]
    [SerializeField] private float staticObstaclePatience = 1.2f;
    [Tooltip("돌아가기 전에 반드시 경적을 먼저 울리고, 울린 뒤 이 시간(초) 동안 비켜 주기를 기다린다")]
    [SerializeField] private float waitAfterHonk = 1.5f;
    [Tooltip("사람(플레이어, NPC)과는 이만큼 더 거리를 둔다")]
    [SerializeField] private float personMargin = 0.9f;
    [Tooltip("앞을 살피는 거리")]
    [SerializeField] private float steerProbeDistance = 6f;
    [Tooltip("앞의 장애물과 이 거리 안이면 멈춘다")]
    [SerializeField] private float steerStopDistance = 1.5f;
    [Tooltip("이전 차체 회전 속도. 씬 호환용으로 보존하며 현재는 사용하지 않는다. Steering Angle Rate로 바퀴 조향 속도를 조절한다")]
    [SerializeField] private float steerTurnRate = 260f;
    [Tooltip("도로 밖을 달릴 때 작물을 밟아 없앤다")]
    [SerializeField] private bool trampleCrops = true;

    [Header("Path Finding (막혔을 때 빈 길 찾기)")]
    [Tooltip("목적지: 자기 차선 위에서 이만큼 앞의 지점. 그 지점이 막혀 있으면 더 앞의 빈 지점을 고른다")]
    [SerializeField] private float planGoalDistance = 12f;
    [Tooltip("길을 찾을 때 좌우로 살피는 범위 (칸)")]
    [SerializeField] private int planSideCells = 8;
    [Tooltip("잔디(도로 밖) 한 칸을 지날 때 드는 추가 비용. 클수록 도로를 고집하고, 작을수록 잔디로 쉽게 나간다")]
    [SerializeField] private float planGrassCost = 1.5f;
    [Tooltip("길 위의 빈 공간으로 인정하는 폭 (차 폭에 더하는 여유). 클수록 넓은 길만 고른다")]
    [SerializeField] private float planClearance = 1.0f; // 차 폭 1.5 + 1.0 = 차 길이(2.5): 어느 방향으로 돌아도 들어가는 크기
    [Tooltip("길을 따라갈 때 이만큼 앞선 지점을 쫓는다. 클수록 모퉁이를 크고 둥글게 돈다")]
    [SerializeField] private float pathLookAhead = 2.8f;
    [Tooltip("기존 길의 막힘을 재검사하는 간격(초). 길이 막혔을 때만 다시 찾는다")]
    [SerializeField] private float replanInterval = 0.8f;

    [Header("차량 운동과 차선 추종")]
    [SerializeField, Tooltip("앞뒤 바퀴 축 사이 거리. 최소 회전 반경을 결정한다"), Min(0.1f)] private float wheelbase = 1.6f;
    [SerializeField, Tooltip("차체 중심에서 뒷바퀴 축까지 거리"), Min(0f)] private float rearAxleOffset = 0.8f;
    [SerializeField, Tooltip("앞바퀴 최대 조향각(도)"), Range(5f, 65f)] private float maxSteeringAngle = 38f;
    [SerializeField, Tooltip("앞바퀴 조향각 변화 속도(도/초)"), Min(1f)] private float steeringAngleRate = 100f;
    [SerializeField, Tooltip("차선 오차를 줄이는 기본 거리. 클수록 완만하게 복귀"), Min(0.5f)] private float trackingDistance = 2f;
    [SerializeField, Tooltip("속도에 비례해 추종 거리를 늘리는 시간(초)"), Min(0f)] private float trackingTime = 0.25f;
    [SerializeField, Tooltip("차선 복귀의 좌우 흔들림 억제. 1 이상 권장"), Min(1f)] private float trackingDamping = 1.15f;
    [SerializeField, Tooltip("곡선 주행 중 허용할 횡가속도. 낮추면 회전 전에 더 감속"), Min(0.1f)] private float cornerAcceleration = 2.5f;
    [SerializeField, Tooltip("교차로 회전의 뒷바퀴 축 기준 반경"), Min(0.5f)] private float intersectionTurnRadius = 3.2f;

    private float steeringAngle;
    private float planDistance;
    private float turnDistance;
    private Vector2? detourGoal;
    private SteeringMath.Reference trackingReference;
    private float previewCurvature;

    // 순수 계산 시작: 물리, 시간, Transform 접근 없이 같은 계산을 외부 시뮬레이션에서도 사용한다.
    internal static class SteeringMath
    {
        internal struct Reference
        {
            internal Vector2 point, tangent;
            internal float curvature;
        }

        internal static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        internal static Vector2 Forward(float degrees)
        {
            double a = degrees * System.Math.PI / 180.0;
            return new Vector2(-(float)System.Math.Sin(a), (float)System.Math.Cos(a));
        }
        internal static float Angle(Vector2 from, Vector2 to) =>
            (float)System.Math.Atan2(Cross(from, to), Vector2.Dot(from, to));

        internal static Vector2 SlewDirection(Vector2 previous, Vector2 requested, float rate, float dt)
        {
            float delta = Angle(previous, requested) * Mathf.Rad2Deg;
            float yaw = (float)System.Math.Atan2(previous.y, previous.x) * Mathf.Rad2Deg - 90f;
            return Forward(yaw + Mathf.Clamp(delta, -rate * dt, rate * dt));
        }

        internal static float Curvature(Vector2 rear, Vector2 forward, Reference reference,
            float speed, float distance, float time, float damping)
        {
            float length = Mathf.Max(0.5f, distance + Mathf.Abs(speed) * time);
            float error = Cross(reference.tangent, rear - reference.point);
            float heading = Angle(reference.tangent, forward);
            // 차선 거리와 방향 오차를 함께 감쇠시킨다. 원호 곡률은 미리 더한다.
            return reference.curvature - error / (length * length) - 2f * damping * heading / length;
        }

        internal static void Step(ref Vector2 center, ref float yaw, ref float steering,
            float speed, float curvature, float dt, float wheelbase, float rearOffset,
            float maxAngle, float angleRate)
        {
            wheelbase = Mathf.Max(0.1f, wheelbase);
            float requested = (float)System.Math.Atan(wheelbase * curvature) * Mathf.Rad2Deg;
            steering = Mathf.MoveTowards(steering, Mathf.Clamp(requested, -maxAngle, maxAngle), angleRate * dt);
            if (Mathf.Abs(speed) < 0.000001f) return; // 바퀴만 조향하고 정지한 차체는 돌리지 않는다.
            float k = (float)System.Math.Tan(steering * Mathf.Deg2Rad) / wheelbase;
            float distance = speed * dt;
            float rotation = distance * k;
            Vector2 forward = Forward(yaw);
            Vector2 rear = center - forward * rearOffset;
            // 일정한 조향각 구간의 원호를 정확히 적분한다.
            float half = rotation * 0.5f;
            float scale = Mathf.Abs(half) < 0.00001f ? 1f : (float)System.Math.Sin(half) / half;
            rear += Forward(yaw + half * Mathf.Rad2Deg) * (distance * scale);
            yaw += rotation * Mathf.Rad2Deg;
            center = rear + Forward(yaw) * rearOffset;
        }

        internal static float Length(List<Vector2> path)
        {
            float result = 0f;
            for (int i = 1; i < path.Count; i++) result += Vector2.Distance(path[i - 1], path[i]);
            return result;
        }

        internal static Vector2 Sample(List<Vector2> path, float distance)
        {
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 delta = path[i] - path[i - 1];
                float length = delta.magnitude;
                if (length < 0.00001f) continue;
                if (distance <= length || i == path.Count - 1)
                    return path[i - 1] + delta * (distance / length); // 끝에서 출구 접선을 연장한다.
                distance -= length;
            }
            return path[0];
        }

        internal static float Project(List<Vector2> path, Vector2 point, float previous, float window)
        {
            float walked = 0f, best = previous, bestError = float.PositiveInfinity;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 delta = path[i] - path[i - 1];
                float length = delta.magnitude;
                if (length < 0.00001f) continue;
                float low = Mathf.Max(previous, walked);
                float high = i == path.Count - 1 ? previous + window : Mathf.Min(previous + window, walked + length);
                if (low <= high)
                {
                    float s = Mathf.Clamp(walked + Vector2.Dot(point - path[i - 1], delta) / length, low, high);
                    float error = (point - (path[i - 1] + delta * ((s - walked) / length))).sqrMagnitude;
                    if (error < bestError) { bestError = error; best = s; }
                }
                walked += length;
                if (walked > previous + window) break;
            }
            return best;
        }

        internal static Reference OnPath(List<Vector2> path, float distance)
        {
            // 꺾인 선의 꼭짓점에서도 접선이 연속으로 바뀌도록 중앙 차분을 사용한다.
            const float span = 0.65f;
            Vector2 a = Sample(path, distance - span), b = Sample(path, distance), c = Sample(path, distance + span);
            Vector2 ab = b - a, bc = c - b;
            return new Reference { point = b, tangent = (c - a).normalized,
                curvature = Angle(ab, bc) / span };
        }

        internal static void BuildTurn(List<Vector2> path, Vector2 start, Vector2 incoming,
            Vector2 outgoing, Vector2 corner, float radius, float exitLength)
        {
            path.Clear();
            Vector2 entry = corner - incoming * radius;
            Vector2 center = entry + outgoing * radius;
            path.Add(start);
            if ((entry - start).sqrMagnitude > 0.0001f) path.Add(entry);
            float sign = Cross(incoming, outgoing);
            Vector2 radial = entry - center;
            const int samples = 64;
            for (int i = 1; i <= samples; i++)
            {
                double angle = sign * System.Math.PI * 0.5 * i / samples;
                float cs = (float)System.Math.Cos(angle), sn = (float)System.Math.Sin(angle);
                path.Add(center + new Vector2(radial.x * cs - radial.y * sn, radial.x * sn + radial.y * cs));
            }
            path.Add(corner + outgoing * (radius + exitLength));
        }
    }
    // 순수 계산 끝

    private BoxCollider2D bodyCollider;
    private float avoidPatience = -1f;
    private float followWaitTimer;      // 앞이 막혀 기다린 시간
    private float blockedSince = -1f;   // 지금의 막힘이 시작된 시각 (막혀 있지 않으면 -1)
    private bool isAvoiding;            // 빈 길을 찾아 돌아가는 중인지 (아니면 차선을 따라 앞차 뒤에서 기다린다)
    private float nextSteerTime;
    private Vector2 steerDirection;     // 지금 가려는 방향
    private float steerClearance;       // 그 방향으로 비어 있는 거리
    private bool steerBlocked;
    private Collider2D steerBlocker;
    private float reverseUntil;

    // 찾아 놓은 길 (지나갈 지점들)과 진행 상황
    private readonly List<Vector2> planPath = new List<Vector2>();
    private float nextPlanTime;
    private int planFailures;

    /// <summary>
    /// 도로 주행을 조향 방식으로 한다. 평소에는 자기 차선 위의 앞쪽 지점을 쫓아가고 앞차가 서면 뒤에서 기다린다.
    /// 경적을 울리고도 오래 막히면, 차선 위 앞쪽의 목적지까지 비어 있는 길을 찾아서(도로를 우선하지만 잔디도 지난다)
    /// 그 길을 따라간다. 움직이기 전에 겹치는지 확인해서 다른 차나 건물과 겹치지 않는다.
    /// </summary>
    private void SteerDrive(float maxSpeed)
    {
        float dt = Time.fixedDeltaTime;
        if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();
        if (avoidPatience < 0f)
            avoidPatience = Random.Range(avoidPatienceRange.x, avoidPatienceRange.y) * (isReckless ? 0.5f : 1f);
        Vector2 pos = rb.position;
        Vector2 dir = SnapToAxis(currentDirection);
        UpdateTracking(pos, dir);
        // 물리 탐지만 저빈도로 수행하고 추종 기준선은 매 물리 프레임 갱신한다.
        if (Time.time >= nextSteerTime)
        {
            nextSteerTime = Time.time + 0.1f;
            ChooseSteering(pos, dir);
        }
        float newAngle = rb.rotation;
        Vector2 newPos = pos;
        if (Time.time < reverseUntil)
        {
            currentSpeed = 0f;
            Vector2 back = pos - AngleToForward(newAngle) * (1.5f * dt);
            if (!IsFootprintBlocked(back, newAngle)) newPos = back;
        }
        else
        {
            Vector2 forward = SteeringMath.Forward(newAngle);
            Vector2 rear = pos - forward * rearAxleOffset;
            float curvature = SteeringMath.Curvature(rear, forward, trackingReference,
                currentSpeed, trackingDistance, trackingTime, trackingDamping);
            float roomSlow = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(steerClearance / Mathf.Max(0.1f, steerProbeDistance)));
            float bend = Mathf.Max(Mathf.Abs(curvature), previewCurvature);
            float cornerSpeed = Mathf.Sqrt(Mathf.Max(0.1f, cornerAcceleration) / Mathf.Max(0.001f, bend));
            float targetSpeed = steerBlocked ? 0f : Mathf.Min(maxSpeed * roomSlow, cornerSpeed);
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed,
                (targetSpeed < currentSpeed ? deceleration : acceleration) * dt);
            SteeringMath.Step(ref newPos, ref newAngle, ref steeringAngle, currentSpeed, curvature,
                dt, wheelbase, rearAxleOffset, maxSteeringAngle, steeringAngleRate);
            // 이동을 취소하면 회전도 함께 취소한다. 제자리에서 차체가 돌아서는 것을 막는다.
            if (IsFootprintBlocked(newPos, newAngle))
            {
                newPos = pos;
                newAngle = rb.rotation;
                currentSpeed = 0f;
            }
        }
        rb.linearVelocity = Vector2.zero;
        rb.MovePosition(newPos);
        rb.MoveRotation(newAngle);
        if (trampleCrops && !IsOnRoad(newPos)) TrampleCropsUnder(newPos, newAngle);
        CheckAndPlayHonk(steerBlocked, steerBlocker);
    }

    private void UpdateTracking(Vector2 center, Vector2 dir)
    {
        Vector2 rear = center - SteeringMath.Forward(rb.rotation) * rearAxleOffset;
        List<Vector2> path = isAvoiding && planPath.Count > 1 ? planPath : turnPath;
        float progress = 0f;
        if (path.Count > 1)
        {
            float old = path == planPath ? planDistance : turnDistance;
            progress = SteeringMath.Project(path, rear, old, Mathf.Max(0.5f, currentSpeed * Time.fixedDeltaTime * 2f));
            if (path == planPath) planDistance = progress; else turnDistance = progress;
            trackingReference = SteeringMath.OnPath(path, progress);
            float length = SteeringMath.Length(path);
            float lateral = Mathf.Abs(SteeringMath.Cross(dir, rear - path[path.Count - 1]));
            float heading = Mathf.Abs(SteeringMath.Angle(dir, SteeringMath.Forward(rb.rotation))) * Mathf.Rad2Deg;
            if (progress >= length - 0.1f && lateral < 0.08f && heading < 2f)
            {
                if (path == planPath)
                {
                    isAvoiding = false;
                    planPath.Clear();
                    detourGoal = null;
                    followWaitTimer = 0f;
                    blockedSince = -1f;
                }
                else EndSteeredTurn();
            }
        }
        if (path.Count < 2)
            trackingReference = new SteeringMath.Reference { point = LanePointAhead(rear, dir, 0f), tangent = dir };
        previewCurvature = Mathf.Abs(trackingReference.curvature);
        if (path.Count > 1)
        {
            // 앞쪽 곡률을 읽어 곡선 진입 전에 감속한다.
            float horizon = Mathf.Max(pathLookAhead, currentSpeed * currentSpeed / Mathf.Max(0.1f, 2f * deceleration) + 1f);
            for (float ahead = 0.5f; ahead <= horizon; ahead += 0.5f)
                previewCurvature = Mathf.Max(previewCurvature, Mathf.Abs(SteeringMath.OnPath(path, progress + ahead).curvature));
        }
        Vector2 target = trackingReference.point + trackingReference.tangent * (trackingDistance + currentSpeed * trackingTime);
        if (path.Count > 1)
        {
            if (path == planPath) target = PathCarrot();
            else TryGetTurnTarget(out target);
        }
        Vector2 requested = (target - rear).normalized;
        // 경로 교체 때도 탐지 방향이 한 프레임에 튀지 않게 제한한다.
        if (steerDirection.sqrMagnitude < 0.5f) steerDirection = SteeringMath.Forward(rb.rotation);
        steerDirection = SteeringMath.SlewDirection(steerDirection, requested, steeringAngleRate, Time.fixedDeltaTime);
    }

    // ── 겹침 방지 (정해진 경로를 따라가는 상태용) ──
    private bool bodyBlocked;

    // 정해진 경로 위를 움직이는 상태인지 (자유 조향으로 달리는 도로 주행은 제외)
    private bool UsesFixedPath()
    {
        switch (currentState)
        {
            case CarState.Drive: return !(useFreeSteering && !isCustomerCar);
            case CarState.Turn:
            case CarState.ExitPub:
            case CarState.RejoinRoute:
                return true;
            case CarState.EnterPub:
                return !isEnterTweening; // 주차칸에 들어가는 마지막 동작은 막지 않는다
            default:
                return false;
        }
    }

    /// <summary>
    /// 지금 가는 방향으로 조금 나아갔을 때 차체가 다른 차나 사람과 겹치게 되는지.
    /// 주차된 차와 건물은 보지 않는다 (주차장 경로는 그 사이를 지나가도록 만들어져 있다).
    /// 이미 겹쳐 있는 상대는, 더 파고드는 방향일 때만 막는다 (빠져나가는 이동은 허용).
    /// </summary>
    private bool IsBodyBlockedAhead()
    {
        if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();

        Vector2 pos = rb.position;
        Vector2 moveDir;
        if (currentState == CarState.ExitPub && isReversingExit) moveDir = -(Vector2)transform.up;
        else if (currentState == CarState.Drive) moveDir = currentDirection;
        else moveDir = transform.up;

        Vector2 ahead = pos + moveDir.normalized * 0.6f;

        foreach (Collider2D hit in Physics2D.OverlapBoxAll(ahead, BodySize() * 0.9f, rb.rotation))
        {
            if (hit == null || hit.isTrigger || hit.gameObject == gameObject) continue;
            if (hit.transform.IsChildOf(transform)) continue;

            bool person = IsPerson(hit);
            CarAI other = person ? null : hit.GetComponentInParent<CarAI>();
            if (!person && other == null) continue;                         // 건물 등은 보지 않는다
            if (other != null && other.currentState == CarState.Parked) continue;
            if (other != null && Time.time < ignoreAllCarsUntil) continue;  // 고착을 푸는 마지막 수단

            // 상대 쪽으로 다가가는 이동일 때만 막는다
            Vector2 center = hit.bounds.center;
            if (Vector2.Distance(ahead, center) < Vector2.Distance(pos, center)) return true;
        }
        return false;
    }

    // 자기 차선 위의 좌표와, 차선 위에서 distance만큼 앞의 지점
    private float LaneCoord(Vector2 dir)
    {
        Vector2 rightOfDir = new Vector2(dir.y, -dir.x);
        return Mathf.Abs(dir.x) < 0.5f
            ? intersectionCenter.x + rightOfDir.x * 1.25f
            : intersectionCenter.y + rightOfDir.y * 1.25f;
    }

    private Vector2 LanePointAhead(Vector2 pos, Vector2 dir, float distance)
    {
        float lane = LaneCoord(dir);
        return Mathf.Abs(dir.x) < 0.5f
            ? new Vector2(lane, pos.y + dir.y * distance)
            : new Vector2(pos.x + dir.x * distance, lane);
    }

    // 어느 방향으로 갈지 정한다
    private void ChooseSteering(Vector2 pos, Vector2 dir)
    {
        if (!isAvoiding)
        {
            Vector2 desired = steerDirection;

            Collider2D blockerAhead;
            float clearAhead = ProbeDistance(pos, desired, out blockerAhead);

            bool blocked = clearAhead < steerStopDistance;
            followWaitTimer = blocked ? followWaitTimer + 0.1f : Mathf.Max(0f, followWaitTimer - 0.2f);
            if (!blocked) blockedSince = -1f;
            else if (blockedSince < 0f) blockedSince = Time.time;

            CarAI carAhead = blockerAhead != null ? blockerAhead.GetComponentInParent<CarAI>() : null;
            bool movingTraffic = carAhead != null && carAhead.currentState != CarState.Abandoned && carAhead.currentState != CarState.Parked;
            float patience = movingTraffic ? avoidPatience : staticObstaclePatience;

            // 순서: 먼저 경적을 울리고, 그래도 비켜 주지 않을 때만 빈 길을 찾아 돌아간다
            bool honkedAtThis = blockedSince >= 0f && lastHonkTime >= blockedSince;
            bool gaveTimeToMove = honkedAtThis && Time.time >= lastHonkTime + waitAfterHonk;

            if (blocked && followWaitTimer >= patience && gaveTimeToMove)
            {
                isAvoiding = true;
                EndSteeredTurn();
                planPath.Clear();
                detourGoal = null;
                nextPlanTime = 0f;
                planFailures = 0;
            }
            else
            {
                steerDirection = desired;
                steerClearance = clearAhead;
                steerBlocked = blocked;
                steerBlocker = blockerAhead;
                return;
            }
        }

        // 돌아가는 중: 목적지(차선 위 앞쪽)까지의 빈 길을 찾아 따라간다.
        // 유효한 길은 유지한다. 검사 주기가 와도 막힌 경우에만 교체한다.
        bool needsPlan = false;
        if (Time.time >= nextPlanTime)
        {
            nextPlanTime = Time.time + replanInterval;
            needsPlan = planPath.Count == 0 || !RemainingPlanClear(pos);
        }
        if (needsPlan)
        {
            if (!PlanPath(pos - SteeringMath.Forward(rb.rotation) * rearAxleOffset, dir))
            {
                planPath.Clear();
                steerBlocked = true;
                steerBlocker = null;
                planFailures++;
                if (planFailures >= 3)
                {
                    planFailures = 0;
                    reverseUntil = Time.time + 0.8f; // 길이 전혀 없으면 조금 물러나서 다시 살핀다
                }
                return;
            }
            planFailures = 0;
        }

        if (planPath.Count < 2) { steerBlocked = true; return; }

        Collider2D pathBlocker;
        steerClearance = ProbeDistance(pos, steerDirection, out pathBlocker);
        steerBlocked = steerClearance < steerStopDistance * 0.6f;
        steerBlocker = steerBlocked ? pathBlocker : null;
        if (steerBlocked) nextPlanTime = Mathf.Min(nextPlanTime, Time.time + 0.3f); // 가던 길이 막혔다: 곧 다시 찾는다
    }

    // ── 길 찾기: 주변을 1칸 단위로 살펴, 목적지까지 비어 있는 칸들을 잇는 가장 싼 길을 찾는다 ──

    private class PlanNode
    {
        public Vector2Int cell;
        public PlanNode parent;
        public float cost;      // 출발점에서 여기까지 든 비용
        public float estimate;  // cost + 목적지까지의 직선 거리
        public bool closed;
    }

    private static readonly Vector2Int[] PlanNeighbors =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    private readonly Dictionary<Vector2Int, bool> planFreeCache = new Dictionary<Vector2Int, bool>();
    private readonly Dictionary<Vector2Int, PlanNode> planNodes = new Dictionary<Vector2Int, PlanNode>();
    private readonly List<PlanNode> planOpen = new List<PlanNode>();

    private static Vector2Int PlanCell(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
    private static Vector2 PlanCenter(Vector2Int c) => new Vector2(c.x + 0.5f, c.y + 0.5f);

    /// <summary>
    /// 지금 위치에서 목적지(자기 차선 위의 앞쪽 빈 지점)까지 빈 길을 찾아 planPath에 넣는다. 못 찾으면 false.
    /// 도로 칸은 싸고 잔디 칸은 비싸게 쳐서, 도로로 갈 수 있으면 도로로 가고 막혔을 때만 잔디로 나간다.
    /// </summary>
    private bool PlanPath(Vector2 pos, Vector2 dir)
    {
        planFreeCache.Clear();
        planNodes.Clear();
        planOpen.Clear();

        Vector2Int start = PlanCell(pos);
        planFreeCache[start] = true; // 지금 서 있는 칸은 당연히 지나갈 수 있다

        // 목적지: 차선 위에서 planGoalDistance 앞. 막혀 있으면 한 칸씩 더 앞을 본다
        Vector2Int goal = start;
        bool goalFound = false;
        for (float d = planGoalDistance; d <= planGoalDistance + 12f; d += 1f)
        {
            Vector2Int candidate = PlanCell(detourGoal ?? LanePointAhead(pos, dir, d));
            if (IsPlanCellFree(candidate))
            {
                goal = candidate;
                goalFound = true;
                break;
            }
        }
        if (!goalFound) return false;
        if (!detourGoal.HasValue) detourGoal = LanePointAhead(PlanCenter(goal), dir, 0f);

        // 살피는 범위: 출발점과 목적지를 감싸는 네모에 좌우 여유를 더한 것
        int margin = Mathf.Max(2, planSideCells);
        int minX = Mathf.Min(start.x, goal.x) - margin, maxX = Mathf.Max(start.x, goal.x) + margin;
        int minY = Mathf.Min(start.y, goal.y) - margin, maxY = Mathf.Max(start.y, goal.y) + margin;

        PlanNode first = new PlanNode { cell = start, cost = 0f, estimate = Vector2.Distance(start, goal) };
        planNodes[start] = first;
        planOpen.Add(first);

        PlanNode reached = null;
        int expanded = 0;
        while (planOpen.Count > 0 && expanded < 900)
        {
            // 가장 유망한 칸을 꺼낸다
            int bestIndex = 0;
            for (int i = 1; i < planOpen.Count; i++)
                if (planOpen[i].estimate < planOpen[bestIndex].estimate) bestIndex = i;
            PlanNode current = planOpen[bestIndex];
            planOpen.RemoveAt(bestIndex);
            if (current.closed) continue;
            current.closed = true;
            expanded++;

            if (current.cell == goal)
            {
                reached = current;
                break;
            }

            foreach (Vector2Int step in PlanNeighbors)
            {
                Vector2Int next = current.cell + step;
                if (next.x < minX || next.x > maxX || next.y < minY || next.y > maxY) continue;
                if (!IsPlanCellFree(next)) continue;

                // 대각선으로 갈 때는 양옆 칸도 비어 있어야 한다 (모서리를 긁고 지나가지 않게)
                bool diagonal = step.x != 0 && step.y != 0;
                if (diagonal && (!IsPlanCellFree(current.cell + new Vector2Int(step.x, 0))
                              || !IsPlanCellFree(current.cell + new Vector2Int(0, step.y)))) continue;

                float stepCost = (diagonal ? 1.414f : 1f) + (IsOnRoad(PlanCenter(next)) ? 0f : planGrassCost);
                float cost = current.cost + stepCost;

                PlanNode node;
                if (planNodes.TryGetValue(next, out node))
                {
                    if (node.closed || cost >= node.cost) continue;
                }
                else
                {
                    node = new PlanNode { cell = next };
                    planNodes[next] = node;
                }

                node.parent = current;
                node.cost = cost;
                node.estimate = cost + Vector2.Distance(next, goal);
                planOpen.Add(node);
            }
        }

        if (reached == null) return false;

        // 목적지에서 거꾸로 따라가며 길을 만든다 (출발 칸은 뺀다)
        planPath.Clear();
        for (PlanNode n = reached; n != null && n.parent != null; n = n.parent) planPath.Add(PlanCenter(n.cell));
        planPath.Reverse();
        if (planPath.Count == 0) return false;

        SmoothPlanPath(pos); // 각진 길을 곧게 편다
        Vector2 exit = detourGoal.Value;
        Vector2 last = planPath[planPath.Count - 1];
        if (!IsStraightClear(last, exit) || !IsStraightClear(exit, exit + dir * 6f)) return false;
        planPath.Add(exit);
        planPath.Add(exit + dir * 6f);
        planPath.Insert(0, pos);
        // 새 경로 좌표계에 현재 위치를 투영하여 진행을 이어간다.
        planDistance = SteeringMath.Project(planPath, pos, 0f, SteeringMath.Length(planPath));
        return true;
    }

    // ── 교차로 회전 (자유 조향) ──
    // 회전할 때 따라갈 곡선 위의 지점들. 비어 있으면 회전 중이 아니다.
    private readonly List<Vector2> turnPath = new List<Vector2>();

    /// <summary>
    /// 교차로 회전을 조향 방식으로 시작한다. 예전처럼 정해진 곡선 위를 미끄러지는 대신,
    /// 같은 모양의 곡선을 "따라갈 길"로 삼아 핸들을 꺾어 돈다. 그래서 도는 중에도 다른 차나 사람과 겹치지 않고,
    /// 길이 막히면 경적을 울리고 기다렸다가 빈 길을 찾아 돌아간다.
    /// 곡선은 지금 위치에서 시작해 나갈 방향의 자기 차선 위에서 끝난다.
    /// </summary>
    private void BeginSteeredTurn(Vector2 exitDir)
    {
        Vector2 incoming = SnapToAxis(spawnDirection);
        Vector2 rear = rb.position - SteeringMath.Forward(rb.rotation) * rearAxleOffset;
        Vector2 corner = Mathf.Abs(incoming.x) < 0.1f
            ? new Vector2(LaneCoord(incoming), LaneCoord(exitDir))
            : new Vector2(LaneCoord(exitDir), LaneCoord(incoming));
        float minimum = wheelbase / Mathf.Tan(maxSteeringAngle * Mathf.Deg2Rad);
        float available = Vector2.Dot(corner - rear, incoming);
        float radius = Mathf.Max(minimum * 1.1f, Mathf.Min(intersectionTurnRadius, available));
        SteeringMath.BuildTurn(turnPath, rear, incoming, exitDir, corner, radius, 8f);
        turnDistance = 0f;
        currentDirection = exitDir;
        isAvoiding = false;
        planPath.Clear();
        detourGoal = null;
        followWaitTimer = 0f;
        blockedSince = -1f;
        nextSteerTime = 0f;
        ChangeState(CarState.Drive);
        StartBlinker(intent);
        hasTriggeredBlinker = true;
    }

    private bool TryGetTurnTarget(out Vector2 target)
    {
        target = Vector2.zero;
        if (turnPath.Count < 2) return false;
        target = CarrotOn(turnPath, trackingDistance);
        return true;
    }


    private void EndSteeredTurn()
    {
        if (turnPath.Count == 0) return;

        turnPath.Clear();
        StopBlinker();
        hasTriggeredBlinker = false;
    }

    // 진행 거리로 목표점을 계산한다. 장애물 판단으로 목표점을 갑자기 바꾸지 않는다.
    private Vector2 CarrotOn(List<Vector2> path, float lookAhead)
    {
        float progress = path == turnPath ? turnDistance : planDistance;
        return SteeringMath.Sample(path, progress + lookAhead + currentSpeed * trackingTime);
    }

    private bool RemainingPlanClear(Vector2 pos)
    {
        if (planPath.Count < 2) return false;
        Vector2 previous = pos;
        float end = Mathf.Min(SteeringMath.Length(planPath), planDistance + Mathf.Max(steerProbeDistance, pathLookAhead));
        for (float s = planDistance + 0.5f; s < end + 0.5f; s += 0.5f)
        {
            Vector2 next = SteeringMath.Sample(planPath, Mathf.Min(s, end));
            if (!IsStraightClear(previous, next)) return false;
            previous = next;
        }
        return true;
    }

    // ── 길 다듬기 ──

    /// <summary>
    /// 칸 중심을 잇는 각진 길을 다듬는다: 중간 지점을 건너뛰고 곧장 갈 수 있으면 건너뛴다.
    /// 건너뛰는 직선이 장애물에 걸리지 않아야 하고, 원래 길보다 잔디를 더 밟게 되는 지름길은 쓰지 않는다
    /// (도로로 돌아가라고 찾은 길을 잔디 대각선으로 바꿔 버리면 안 된다).
    /// </summary>
    private void SmoothPlanPath(Vector2 startPos)
    {
        if (planPath.Count < 2) return;

        List<Vector2> smoothed = new List<Vector2>(planPath.Count);
        Vector2 anchor = startPos;
        int i = 0;
        while (i < planPath.Count)
        {
            // 지금 자리(anchor)에서 곧장 갈 수 있는 가장 먼 지점을 찾는다 (너무 많이 검사하지 않게 8개까지만 내다본다)
            int best = i;
            int last = Mathf.Min(planPath.Count - 1, i + 8);
            for (int j = last; j > i; j--)
            {
                if (IsShortcutOk(anchor, i, j))
                {
                    best = j;
                    break;
                }
            }

            smoothed.Add(planPath[best]);
            anchor = planPath[best];
            i = best + 1;
        }

        planPath.Clear();
        planPath.AddRange(smoothed);
    }

    // from에서 planPath[toIndex]까지 곧장 가도 되는지 (firstSkipped ~ toIndex-1 지점을 건너뛴다)
    private bool IsShortcutOk(Vector2 from, int firstSkipped, int toIndex)
    {
        Vector2 to = planPath[toIndex];
        if (!IsStraightClear(from, to)) return false;

        // 지름길이 밟는 잔디가, 건너뛰는 원래 길이 밟던 잔디보다 많으면 쓰지 않는다
        int grassOnOriginal = 0;
        for (int k = firstSkipped; k <= toIndex; k++)
            if (!IsOnRoad(planPath[k])) grassOnOriginal++;

        float length = Vector2.Distance(from, to);
        int samples = Mathf.Max(1, Mathf.CeilToInt(length));
        int grassOnShortcut = 0;
        for (int k = 1; k <= samples; k++)
            if (!IsOnRoad(Vector2.Lerp(from, to, k / (float)samples))) grassOnShortcut++;

        return grassOnShortcut <= grassOnOriginal;
    }

    // 두 지점 사이를 차가 곧장 지나갈 수 있는지 (차 폭에 여유를 둔 띠 안에 장애물과 사람이 없어야 한다)
    private bool IsStraightClear(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.05f) return true;

        Vector2 direction = delta / length;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        Vector2 size = new Vector2(BodySize().x + planClearance * 0.6f, BodySize().x);

        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(from, size, angle, direction, length))
        {
            if (hit.distance <= 0.02f) continue; // 출발 자리에서 이미 닿아 있는 것은 본다고 달라지지 않는다
            if (IsSolidObstacle(hit.collider)) return false;
        }

        Vector2 safeSize = size + new Vector2(personMargin * 2f, 0f);
        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(from, safeSize, angle, direction, length))
        {
            if (IsPerson(hit.collider)) return false;
        }
        return true;
    }

    /// <summary>
    /// 길 위에서 지금 쫓아갈 지점. 다음 지점을 그대로 쫓으면 꺾이는 곳마다 각지게 돌기 때문에,
    /// 길을 따라 pathLookAhead만큼 앞선 지점을 쫓아서 모퉁이를 둥글게 돈다.
    /// 장애물은 별도의 정지 및 재탐색 판단으로 처리한다.
    /// </summary>
    private Vector2 PathCarrot()
    {
        return CarrotOn(planPath, pathLookAhead);
    }

    // 이 칸을 차가 지나갈 수 있는지 (차 폭에 여유를 더한 크기로 확인한다)
    private bool IsPlanCellFree(Vector2Int cell)
    {
        bool free;
        if (planFreeCache.TryGetValue(cell, out free)) return free;

        Vector2 center = PlanCenter(cell);
        free = Mathf.Abs(center.x) < 48f && Mathf.Abs(center.y) < 48f; // 맵 밖은 가지 않는다

        if (free)
        {
            float size = BodySize().x + planClearance;
            foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, new Vector2(size, size), 0f))
            {
                if (IsSolidObstacle(hit)) { free = false; break; }
            }
        }

        if (free)
        {
            // 사람 근처 칸은 피한다
            float safe = BodySize().x + planClearance + personMargin * 2f;
            foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, new Vector2(safe, safe), 0f))
            {
                if (IsPerson(hit)) { free = false; break; }
            }
        }

        planFreeCache[cell] = free;
        return free;
    }

    private static Vector2 AngleToForward(float angleDeg)
    {
        float r = angleDeg * Mathf.Deg2Rad;
        return new Vector2(-Mathf.Sin(r), Mathf.Cos(r));
    }

    private Vector2 BodySize()
    {
        if (bodyCollider == null) return new Vector2(1.5f, 2.5f);
        Vector3 scale = bodyCollider.transform.lossyScale;
        return new Vector2(bodyCollider.size.x * Mathf.Abs(scale.x), bodyCollider.size.y * Mathf.Abs(scale.y));
    }

    // 차가 부딪히는 물체인지 (통과할 수 있는 것, 자기 자신은 제외)
    private bool IsSolidObstacle(Collider2D col)
    {
        if (col == null || col.isTrigger || col.gameObject == gameObject) return false;
        if (col.transform.IsChildOf(transform)) return false;

        // 고착을 푸는 마지막 수단: 아주 오래 갇혔을 때만 잠깐 다른 차를 무시한다 (사람과 건물은 무시하지 않는다)
        if (Time.time < ignoreAllCarsUntil && col.GetComponentInParent<CarAI>() != null) return false;
        return true;
    }

    // direction 쪽으로 차체가 지나갈 수 있는 거리 (steerProbeDistance까지). 이미 겹쳐 있는 물체는 빠져나올 수 있게 무시한다.
    private float ProbeDistance(Vector2 pos, Vector2 direction, out Collider2D blocker)
    {
        blocker = null;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        float best = steerProbeDistance;

        // 차체보다 조금 넓게 살펴서, 겨우 지나갈 만한 좁은 틈으로는 들어가지 않는다
        Vector2 probeSize = new Vector2(BodySize().x + 0.35f, BodySize().y * 0.9f);
        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(pos, probeSize, angle, direction, steerProbeDistance))
        {
            if (!IsSolidObstacle(hit.collider) || hit.distance <= 0.02f) continue;
            if (hit.distance < best)
            {
                best = hit.distance;
                blocker = hit.collider;
            }
        }

        // 사람은 차체보다 넓은 폭으로 한 번 더 살펴서, 옆을 스치며 지나가지 않게 한다
        Vector2 wideSize = BodySize() * 0.9f + new Vector2(personMargin * 2f, 0f);
        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(pos, wideSize, angle, direction, steerProbeDistance))
        {
            if (!IsPerson(hit.collider)) continue;
            float distance = Mathf.Max(0f, hit.distance - personMargin);
            if (distance < best)
            {
                best = distance;
                blocker = hit.collider;
            }
        }
        return best;
    }

    private static bool IsPerson(Collider2D col)
    {
        return col != null && !col.isTrigger && (col.CompareTag("Player") || col.CompareTag("NPC"));
    }

    // 이 위치와 각도로 차를 놓으면 무언가와 겹치는지 (지금 이미 겹쳐 있는 물체는 빠져나올 수 있게 봐준다)
    private bool IsFootprintBlocked(Vector2 pos, float angleDeg)
    {
        Vector2 size = BodySize() * 0.92f;
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(pos, size, angleDeg))
        {
            if (!IsSolidObstacle(hit)) continue;
            // 이미 겹쳐 있는 상대: 빠져나가는 이동은 허용하고, 더 파고드는 이동은 막는다
            bool alreadyOverlapping = hit.OverlapPoint(rb.position)
                || (bodyCollider != null && hit.Distance(bodyCollider).isOverlapped);
            if (alreadyOverlapping)
            {
                Vector2 center = hit.bounds.center;
                if (Vector2.Distance(pos, center) >= Vector2.Distance(rb.position, center)) continue;
            }
            return true;
        }

        // 사람 근처로는 다가가지 않는다: 여유를 둔 범위 안에 사람이 있고, 이 이동이 그 사람 쪽으로 가는 것이면 막는다
        // (이미 가까이 붙어 있더라도 멀어지는 이동은 허용해서 차가 갇히지 않게 한다)
        Vector2 safeSize = size + new Vector2(personMargin * 2f, personMargin * 2f);
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(pos, safeSize, angleDeg))
        {
            if (!IsPerson(hit)) continue;
            Vector2 person = hit.bounds.center;
            if (Vector2.Distance(pos, person) < Vector2.Distance(rb.position, person) + 0.0005f) return true;
        }
        return false;
    }

    // 십자 도로 위인지 (도로 중심선에서 도로 폭의 절반 안쪽)
    private bool IsOnRoad(Vector2 pos)
    {
        return Mathf.Abs(pos.x - intersectionCenter.x) <= 2.5f || Mathf.Abs(pos.y - intersectionCenter.y) <= 2.5f;
    }

    // 차 밑에 깔린 작물을 밟아 없앤다
    private void TrampleCropsUnder(Vector2 pos, float angleDeg)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(pos, BodySize() * 0.85f, angleDeg))
        {
            if (hit == null) continue;
            CropNode crop = hit.GetComponent<CropNode>();
            if (crop != null) crop.Trample();
        }
    }

    // ── 고착 해소 (서로 막고 서 있거나, 길을 잃고 멈춘 차) ──
    [Header("Stuck Recovery (고착 해소)")]
    [Tooltip("서로가 서로를 막고 이 시간(초) 이상 서 있으면, 한쪽이 상대를 무시하고 먼저 지나간다")]
    [SerializeField] private float mutualBlockSeconds = 4f;
    [Tooltip("이 시간(초) 이상 한자리에 서 있으면 강제로 푼다 (막힌 차는 차들을 무시하고 빠져나가고, 길을 잃은 차는 차선을 다시 찾는다)")]
    [SerializeField] private float hardStuckSeconds = 15f;
    [Tooltip("상대를 무시하고 지나가는 시간(초)")]
    [SerializeField] private float pushThroughSeconds = 4f;

    private Collider2D ignoredObstacle;     // 잠깐 무시하는 상대 차 (서로 막았을 때 먼저 가는 쪽이 쓴다)
    private float ignoreObstacleUntil;
    private float ignoreAllCarsUntil;       // 이 시각까지 모든 차를 무시한다 (사람은 무시하지 않는다)
    private float stillTimer;               // 한자리에 서 있은 시간
    private Vector2 stillPosition;
    private int hardStuckCount;

    // 차마다 다른 고유 번호 (서로 막았을 때 누가 먼저 갈지 정하는 데 쓴다)
    private static int nextCarSerial;
    private int carSerial = -1;

    /// <summary>
    /// 움직여야 하는 상태인데 한자리에 오래 서 있는 차를 풀어 준다. 매 물리 프레임 호출한다.
    ///  1단계: 두 차가 서로를 막고 있으면(예: 좌회전 차와 우회전 차), 한쪽이 상대를 레이더에서 잠깐 무시하고 먼저 지나간다.
    ///         (레이더만 무시한다. 차체가 실제로 겹치게 되는 이동은 여전히 막힌다)
    ///  2단계: 그래도 오래 서 있으면 강제로 푼다. 차에 막혀 있으면 모든 차를 잠깐 무시하고 빠져나가고,
    ///         막힌 것도 없는데 서 있으면(길을 잃음) 가까운 차선을 다시 찾아 복귀한다.
    ///  3단계: 여러 번 풀어도 안 되면, 화면 밖에 있을 때 조용히 없앤다.
    /// </summary>
    private void UpdateStuckRecovery()
    {
        if (carSerial < 0) carSerial = nextCarSerial++;

        bool shouldBeMoving = currentState == CarState.Drive || currentState == CarState.Turn
            || currentState == CarState.EnterPub || currentState == CarState.ExitPub
            || currentState == CarState.RejoinRoute
            || currentState == CarState.WaitIntersection;

        Vector2 pos = transform.position;

        // 주차칸이 나기를 기다리는 것은 정상적인 대기다
        if (!shouldBeMoving || isWaitingToEnterPub || isEnterTweening)
        {
            stillTimer = 0f;
            stillPosition = pos;
            hardStuckCount = 0;
            return;
        }

        if ((pos - stillPosition).sqrMagnitude > 0.04f)
        {
            stillTimer = 0f;
            stillPosition = pos;
            hardStuckCount = 0;
            return;
        }

        stillTimer += Time.fixedDeltaTime;

        // 1단계: 서로 막고 서 있는 두 차 중 한쪽(고유 번호가 작은 쪽)이 먼저 지나간다
        if (stillTimer >= mutualBlockSeconds && Time.time >= ignoreObstacleUntil && currentBlockingTarget != null)
        {
            CarAI other = currentBlockingTarget.GetComponent<CarAI>();
            bool mutual = other != null && other.currentBlockingTarget != null
                && other.currentBlockingTarget.gameObject == gameObject;

            if (mutual && carSerial < other.carSerial)
            {
                ignoredObstacle = currentBlockingTarget;
                ignoreObstacleUntil = Time.time + pushThroughSeconds;
                isPathBlocked = false;
            }
        }

        // 2단계: 너무 오래 서 있으면 강제로 푼다
        if (stillTimer < hardStuckSeconds) return;

        stillTimer = hardStuckSeconds * 0.5f; // 풀리지 않으면 조금 뒤에 다시 시도한다
        hardStuckCount++;

        // 3단계: 여러 번 시도해도 그대로면, 보이지 않을 때 없앤다
        if (hardStuckCount >= 3 && !IsVisibleToCamera())
        {
            if (IntersectionManager.Instance != null) IntersectionManager.Instance.UnregisterCar(this);
            Destroy(gameObject);
            return;
        }

        if (currentState == CarState.WaitIntersection)
        {
            // 교차로에서 통행 순서를 영영 못 받은 경우: 기다리지 않고 진입한다
            if (IntersectionManager.Instance != null) IntersectionManager.Instance.UnregisterCar(this);
            GiveRightOfWay();
        }
        else if (isPathBlocked || bodyBlocked)
        {
            // 차에 막혀 있다: 앞차도 오래 서 있을 때만(정상적으로 줄 서 있는 게 아닐 때만)
            // 마지막 수단으로 잠깐 모든 차를 무시하고 빠져나간다 (이때만 차가 겹쳐 지나갈 수 있다)
            CarAI blocker = currentBlockingTarget != null ? currentBlockingTarget.GetComponent<CarAI>() : null;
            bool blockerStuckToo = blocker != null ? blocker.stillTimer >= hardStuckSeconds * 0.5f : bodyBlocked;
            if (blockerStuckToo)
            {
                ignoreAllCarsUntil = Time.time + pushThroughSeconds;
                isPathBlocked = false;
            }
        }
        else if (currentState == CarState.Drive || currentState == CarState.Turn
            || currentState == CarState.RejoinRoute)
        {
            // 막힌 것도 없는데 서 있다 = 길을 잃었다: 가까운 차선을 다시 찾는다
            RecoverLostRoute();
        }
    }

    // 지금 서 있는 곳에서 가까운 도로 차선을 다시 찾아 직진 주행으로 복귀한다. 도로 밖이면 그 자리에 세워 둔다.
    private void RecoverLostRoute()
    {
        StopBlinker();
        hasTriggeredBlinker = false;
        if (IntersectionManager.Instance != null) IntersectionManager.Instance.UnregisterCar(this);
        isWaitingAtIntersection = false;
        isRegistered = false;

        Vector2 heading = currentDirection.sqrMagnitude > 0.01f ? currentDirection : (Vector2)transform.up;
        resumeRouteDir = SnapToAxis(heading);
        resumeKeepIntent = false;
        resumeWasCustomer = false;
        isCustomerCar = false;

        if (TryPickRejoinRoad())
        {
            ApplyResumeIntent();
            ChangeState(CarState.RejoinRoute);
        }
        else
        {
            BecomeAbandoned();
        }
    }

    // ── 하차 후 복귀 / 방치 ──
    [Header("After Player Exit")]
    [Tooltip("도로 중심선에서 이 거리 안에 있으면 '도로 위'로 본다 (도로 폭 5칸의 절반 2.5 + 여유)")]
    [SerializeField] private float roadHalfWidth = 3f;
    [Tooltip("방치된 차가 화면 밖에 이 시간(초) 이상 있으면 사라진다")]
    [SerializeField] private float abandonedDespawnSeconds = 20f;
    [Tooltip("화면 가장자리에서 이만큼 더 벗어나야 '화면 밖'으로 본다 (뷰포트 비율)")]
    [SerializeField] private float abandonedOffscreenMargin = 0.15f;

    private float abandonedOffscreenTimer = 0f;

    /// <summary>
    /// 지금 서 있는 곳이 도로 위인지 확인하고, 복귀할 도로 방향(resumeRouteDir)을 정한다.
    /// 원래 가던 도로 위라면 원래 방향을 그대로 쓰고, 다른 도로 위라면 차가 바라보는 쪽으로 그 도로를 달린다.
    /// 도로가 아니거나 차선까지 가는 길에 건물/벽이 있으면 false.
    /// </summary>
    private bool TryPickRejoinRoad()
    {
        Vector2 pos = transform.position;
        bool onVerticalRoad = Mathf.Abs(pos.x - intersectionCenter.x) <= roadHalfWidth;
        bool onHorizontalRoad = Mathf.Abs(pos.y - intersectionCenter.y) <= roadHalfWidth;
        if (!onVerticalRoad && !onHorizontalRoad) return false;

        bool originalIsVertical = Mathf.Abs(resumeRouteDir.x) < 0.5f;
        bool useVertical;
        if (onVerticalRoad && onHorizontalRoad) useVertical = originalIsVertical; // 교차로 안: 원래 가던 도로 우선
        else useVertical = onVerticalRoad;

        if (useVertical != originalIsVertical)
        {
            // 원래와 다른 도로에 세웠다: 차가 바라보는 쪽으로 이 도로를 달리게 한다
            Vector2 facing = transform.up;
            if (useVertical) resumeRouteDir = new Vector2(0f, facing.y >= 0f ? 1f : -1f);
            else resumeRouteDir = new Vector2(facing.x >= 0f ? 1f : -1f, 0f);
            resumeKeepIntent = false;
            resumeWasCustomer = false;
            isCustomerCar = false;
        }

        // 차선 위 합류 지점까지 가는 길에 건물/벽 같은 고정 장애물이 있으면 복귀하지 않는다
        Vector2 dir = resumeRouteDir;
        Vector2 rightOfDir = new Vector2(dir.y, -dir.x);
        float laneCoord = useVertical
            ? intersectionCenter.x + rightOfDir.x * 1.25f
            : intersectionCenter.y + rightOfDir.y * 1.25f;
        float lateral = useVertical ? laneCoord - pos.x : laneCoord - pos.y;
        float lookAhead = Mathf.Max(3f, Mathf.Abs(lateral) * 1.5f + 2f);
        Vector2 target = useVertical
            ? new Vector2(laneCoord, pos.y + dir.y * lookAhead)
            : new Vector2(pos.x + dir.x * lookAhead, laneCoord);

        return !IsStaticObstacleBetween(pos, target);
    }

    // 두 점 사이에 움직이지 않는 장애물(건물, 벽 등)이 있는지. 차량/플레이어/NPC/트리거는 장애물로 치지 않는다.
    private bool IsStaticObstacleBetween(Vector2 from, Vector2 to)
    {
        RaycastHit2D[] hits = Physics2D.LinecastAll(from, to);
        foreach (RaycastHit2D hit in hits)
        {
            Collider2D col = hit.collider;
            if (col == null || col.isTrigger || col.gameObject == gameObject) continue;
            if (col.transform.IsChildOf(transform)) continue;
            if (col.GetComponentInParent<CarAI>() != null) continue;
            if (col.CompareTag("Player") || col.CompareTag("NPC")) continue;
            return true;
        }
        return false;
    }

    private void BecomeAbandoned()
    {
        isCustomerCar = false;
        isWaitingToEnterPub = false;
        currentSpeed = 0f;
        isPathBlocked = false;
        currentBlockingTarget = null;
        abandonedOffscreenTimer = 0f;
        StopBlinker();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        ChangeState(CarState.Abandoned);
    }

    // 방치된 차: 움직이지 않는다. 플레이어가 다시 탈 수 있고, 화면 밖에 오래 있으면 사라진다.
    private void UpdateAbandoned()
    {
        currentSpeed = 0f;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (IsVisibleToCamera())
        {
            abandonedOffscreenTimer = 0f;
            return;
        }

        abandonedOffscreenTimer += Time.fixedDeltaTime;
        if (abandonedOffscreenTimer >= abandonedDespawnSeconds)
        {
            if (IntersectionManager.Instance != null) IntersectionManager.Instance.NotifyCarCleared(this);
            Destroy(gameObject);
        }
    }

    private bool IsVisibleToCamera()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 view = cam.WorldToViewportPoint(transform.position);
        float m = abandonedOffscreenMargin;
        return view.x >= -m && view.x <= 1f + m && view.y >= -m && view.y <= 1f + m;
    }

    private void UpdateRejoinRoute()
    {
        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        // 자유 조향을 쓰면 따로 복귀할 필요가 없다: 도로 주행 자체가 어디서든 자기 차선을 찾아가고 장애물도 피한다
        if (useFreeSteering && !isCustomerCar)
        {
            currentDirection = resumeRouteDir;
            EndSteeredTurn();
            planPath.Clear();
            isAvoiding = false;
            detourGoal = null;
            steeringAngle = 0f;
            steerDirection = SteeringMath.Forward(rb.rotation);
            nextSteerTime = 0f;
            nextPlanTime = 0f;
            ChangeState(CarState.Drive);
            return;
        }

        Vector2 pos = transform.position;
        Vector2 dir = resumeRouteDir;
        bool vertical = Mathf.Abs(dir.x) < 0.5f;

        // 진행 방향 오른쪽 차선 좌표 (교차로 중심에서 1.25 떨어진 위치: 위=1.75, 아래=-0.75, 오른쪽=-0.75, 왼쪽=1.75)
        Vector2 rightOfDir = new Vector2(dir.y, -dir.x);
        float laneCoord = vertical
            ? intersectionCenter.x + rightOfDir.x * 1.25f
            : intersectionCenter.y + rightOfDir.y * 1.25f;
        float lateral = vertical ? laneCoord - pos.x : laneCoord - pos.y;

        // 차선에 정렬되고 방향도 맞으면 복귀 완료 → 평소 주행(Drive)으로 전환
        if (Mathf.Abs(lateral) < 0.15f && Vector2.Angle(transform.up, dir) < 10f)
        {
            Vector2 snapped = vertical ? new Vector2(laneCoord, pos.y) : new Vector2(pos.x, laneCoord);
            transform.position = snapped;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, 0, angle - 90f);
            currentDirection = dir;
            ChangeState(CarState.Drive);
            return;
        }

        // 차선 위 앞쪽 점을 목표로 비스듬히 합류 (옆으로 멀수록 더 멀리 내다본다)
        float lookAhead = Mathf.Max(3f, Mathf.Abs(lateral) * 1.5f + 2f);
        Vector2 target = vertical
            ? new Vector2(laneCoord, pos.y + dir.y * lookAhead)
            : new Vector2(pos.x + dir.x * lookAhead, laneCoord);

        UpdateRadarAndSpeed(normalSpeed * 0.6f);
        if (currentSpeed <= 0.01f)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toTarget = target - pos;
        currentDirection = toTarget.normalized;
        float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
        Quaternion targetRotation = Quaternion.Euler(0, 0, rotAngle - 90f);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * pubRotationSpeed);

        rb.MovePosition(Vector2.MoveTowards(pos, target, currentSpeed * Time.fixedDeltaTime));
    }

    public void StartBlinker(TurnIntent turnIntent)
    {
        if (turnIntent == TurnIntent.Straight) return;
        
        StopBlinker();

        SpriteRenderer target = (turnIntent == TurnIntent.TurnLeft) ? leftBlinker : rightBlinker;
        if (target != null)
        {
            blinkerCoroutine = StartCoroutine(BlinkerRoutine(target));
        }
    }

    public void StopBlinker()
    {
        if (blinkerCoroutine != null)
        {
            StopCoroutine(blinkerCoroutine);
            blinkerCoroutine = null;
        }
        if (leftBlinker != null) leftBlinker.enabled = false;
        if (rightBlinker != null) rightBlinker.enabled = false;
    }

    private IEnumerator BlinkerRoutine(SpriteRenderer targetBlinker)
    {
        while (true)
        {
            targetBlinker.enabled = !targetBlinker.enabled;
            yield return new WaitForSeconds(0.25f);
        }
    }

    private void PlayHonk(Collider2D blockingTarget)
    {
        if (audioSource != null && honkSound != null)
        {
            audioSource.PlayOneShot(honkSound);
        }

        showHonkVisualTimer = 0.6f;
        if (honkVisualPrefab != null)
        {
            GameObject visual = Instantiate(honkVisualPrefab, transform.position + Vector3.up * 1.5f, Quaternion.identity);
            Destroy(visual, 0.6f);
        }

        if (blockingTarget != null)
        {
            IHonkListener directListener = blockingTarget.GetComponent<IHonkListener>();
            directListener?.OnHeardHonk(transform.position);
        }

        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, honkRadius);
        foreach (var hit in hits)
        {
            if (blockingTarget != null && hit == blockingTarget) continue;
            IHonkListener listener = hit.GetComponent<IHonkListener>();
            listener?.OnHeardHonk(transform.position);
        }
    }

    void OnDrawGizmosSelected()
    {
        // 1. 클락션 반경 표시 (노란색 와이어)
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, honkRadius);

        Vector2 moveDir = isReversingExit ? -((Vector2)transform.up) : currentDirection;
        Vector2 origin = (Vector2)transform.position + moveDir * rayForwardOffset;
        Vector2 perp = new Vector2(-moveDir.y, moveDir.x);
        Vector2 leftRayOrigin = origin - perp * raySideOffset;
        Vector2 rightRayOrigin = origin + perp * raySideOffset;

        // 2. 부채꼴(Cone) 레이더 시각화 (감지 시 빨간색, 정상 시 녹색)
        Gizmos.color = isObstacleDetected ? Color.red : Color.green;
        float halfAngle = radarConeAngle / 2f;
        
        float baseAngle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
        float leftAngle = (baseAngle + halfAngle) * Mathf.Deg2Rad;
        float rightAngle = (baseAngle - halfAngle) * Mathf.Deg2Rad;
        
        Vector2 leftDir = new Vector2(Mathf.Cos(leftAngle), Mathf.Sin(leftAngle));
        Vector2 rightDir = new Vector2(Mathf.Cos(rightAngle), Mathf.Sin(rightAngle));
        
        Vector2 leftPoint = origin + leftDir * currentEffectiveRadarDist;
        Vector2 rightPoint = origin + rightDir * currentEffectiveRadarDist;
        Vector2 centerPoint = origin + moveDir * currentEffectiveRadarDist;
        
        // 부채꼴 좌우 경계선 및 호(Arc) 연결선 그리기
        Gizmos.DrawLine(origin, leftPoint);
        Gizmos.DrawLine(origin, rightPoint);
        Gizmos.DrawLine(leftPoint, centerPoint);
        Gizmos.DrawLine(centerPoint, rightPoint);

        // 3. 좌/우 측면 직선 레이더 시각화 (각각 충돌 시 빨간색, 정상 시 녹색)
        Gizmos.color = isLeftRayHit ? Color.red : Color.green;
        Gizmos.DrawLine(leftRayOrigin, leftRayOrigin + moveDir * currentEffectiveRadarDist);

        Gizmos.color = isRightRayHit ? Color.red : Color.green;
        Gizmos.DrawLine(rightRayOrigin, rightRayOrigin + moveDir * currentEffectiveRadarDist);
    }
}
