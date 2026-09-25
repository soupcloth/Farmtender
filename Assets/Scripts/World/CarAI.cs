using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum TurnIntent { Straight, TurnLeft, TurnRight }

[RequireComponent(typeof(Rigidbody2D))]
public class CarAI : MonoBehaviour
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

    public enum CarState { Drive, WaitIntersection, Turn, EnterPub, Parked, ExitPub }
    public CarState currentState = CarState.Drive;
    
    [Header("Pub Parking")]
    public bool isCustomerCar = false;
    [SerializeField] private float pubCorneringSpeed = 3.2f; // 주차장 전용 서행 속도 (기본 3.2f)
    [SerializeField] private float pubRotationSpeed = 10.0f;  // 주차장 부드러운 차체 회전 속도 (Slerp)
    private int parkingSlotIndex = -1;
    private Transform currentTargetSpot;
    private float parkedTimer = 0f;
    private bool isInitialized = false;
    private Queue<Vector2> parkingPath = new Queue<Vector2>();
    private Vector2 exitLaneDirection = Vector2.left;
    private float exitLaneY = 1.75f;
    private TurnIntent exitTurnIntent = TurnIntent.Straight;
    private bool isReversingExit = false;

    [Header("Blinkers")]
    [SerializeField] private SpriteRenderer leftBlinker;
    [SerializeField] private SpriteRenderer rightBlinker;
    private Coroutine blinkerCoroutine;
    private bool hasTriggeredBlinker = false;

    [Header("Honk Settings")]
    public float honkWaitTime = 2.5f;       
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
        
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.spatialBlend = 0f; 
        audioSource.playOnAwake = false;
        audioSource.volume = 1.0f;
        audioSource.mute = false;

        Sprite circleSprite = CreateCircleSprite();
        blinkerLeftObj = CreateBlinker("Blinker_Left", circleSprite, new Vector3(-0.5f, 0.8f, 0f));
        blinkerRightObj = CreateBlinker("Blinker_Right", circleSprite, new Vector3(0.5f, 0.8f, 0f));
        
        leftBlinker = blinkerLeftObj.GetComponent<SpriteRenderer>();
        rightBlinker = blinkerRightObj.GetComponent<SpriteRenderer>();
    }

    void Start()
    {
        StartCoroutine(RadarTickRoutine());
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
        
        if (intent != TurnIntent.Straight)
        {
            p0 = transform.position; 
            Vector2 targetDir = GetExitDirection(spawnDirection, intent);
            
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
    }

    void FixedUpdate()
    {
        if (!isInitialized && spawnDirection != Vector2.zero)
        {
            if (Random.value < 0.35f)
            {
                if (spawnDirection.x < -0.5f) // East spawn -> heading West
                {
                    intent = TurnIntent.Straight;
                    isCustomerCar = true;
                }
                else if (spawnDirection.y < -0.5f) // North spawn -> heading South
                {
                    intent = TurnIntent.TurnRight; // Turns West onto westbound lane
                    isCustomerCar = true;
                }
                else if (spawnDirection.y > 0.5f) // South spawn -> heading North
                {
                    intent = TurnIntent.TurnLeft; // Turns West onto westbound lane
                    isCustomerCar = true;
                }
            }
            isInitialized = true;
        }

        switch (currentState)
        {
            case CarState.Drive: UpdateDrive(); break;
            case CarState.WaitIntersection: UpdateWaitIntersection(); break;
            case CarState.Turn: UpdateTurn(); break;
            case CarState.EnterPub: UpdateEnterPub(); break;
            case CarState.Parked: UpdateParked(); break;
            case CarState.ExitPub: UpdateExitPub(); break;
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

    private IEnumerator RadarTickRoutine()
    {
        var wait = new WaitForSeconds(0.15f);
        while (true)
        {
            if (currentState == CarState.Parked || currentState == CarState.WaitIntersection)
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
        float targetSpeed = isPathBlocked ? 0f : maxTargetSpeed;
        float accel = (targetSpeed < currentSpeed) ? (isPathBlocked ? deceleration : acceleration * 2f) : acceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.fixedDeltaTime);
        
        CheckAndPlayHonk(isPathBlocked, currentBlockingTarget);
    }

    private void CheckAndPlayHonk(bool isBlocked, Collider2D blockingTarget)
    {
        // 주차 상태(Parked)에서는 절대 클락션을 울리지 않도록 강력 예외 처리
        if (currentState == CarState.Parked)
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

    private void CheckPubEntrance()
    {
        if (isCustomerCar && PubParkingManager.Instance != null && PubParkingManager.Instance.entranceNode != null)
        {
            float pubX = PubParkingManager.Instance.entranceNode.position.x; // 진입로 도로 중심 X (-5.0f)

            // 서쪽으로 진행(currentDirection.x < -0.5f)하며 펍 입구 동쪽에 위치한 차량 판정
            if (currentDirection.x < -0.5f && transform.position.x > pubX - 0.5f)
            {
                float distToEntrance = transform.position.x - pubX;

                // 1. 입구 전방 3.0타일 거리에서 우측 깜빡이 작동
                if (distToEntrance <= 3.0f && !hasTriggeredBlinker)
                {
                    StartBlinker(TurnIntent.TurnRight); // 서행 차선 기준 우측 북쪽 공터로 진입
                    hasTriggeredBlinker = true;
                }

                // 2. 도로 시작점을 반쯤 지났을 때(차량이 도로 중심 x 좌표에 도달했을 때) 코너링 진입 시작
                if (distToEntrance <= 0.1f)
                {
                    Transform spot;
                    int idx;
                    if (PubParkingManager.Instance.TryReserveSlot(out spot, out idx))
                    {
                        parkingSlotIndex = idx;
                        currentTargetSpot = spot;

                        parkingPath.Clear();
                        // 1. 펍 문 Y좌표(y ≈ 6.0f) 기준: 1차로 도로 정중앙(pubX)으로 90도 커브 진입 완료 지점
                        parkingPath.Enqueue(new Vector2(pubX, 6.0f));
                        // 2. EntranceNode (펍 입구 끝단 y = 21.5f)까지 1차로 도로 중앙으로 직진
                        parkingPath.Enqueue(PubParkingManager.Instance.entranceNode.position);
                        // 3. 할당된 주차 슬롯 앞의 진입 대기 지점 (Aisle)
                        parkingPath.Enqueue(new Vector2(spot.position.x, PubParkingManager.Instance.entranceNode.position.y));
                        // 4. 최종 주차 슬롯 위치
                        parkingPath.Enqueue(spot.position);

                        ChangeState(CarState.EnterPub);
                    }
                    else
                    {
                        // 주차 공간이 부족하여 진입 실패 시 일반 주행으로 전환 및 깜빡이 소등
                        isCustomerCar = false;
                        StopBlinker();
                        hasTriggeredBlinker = false;
                    }
                }
            }
        }
    }

    private void UpdateEnterPub()
    {
        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        UpdateRadarAndSpeed(pubCorneringSpeed);

        if (currentSpeed <= 0.01f)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        if (parkingPath.Count > 0)
        {
            Vector2 targetPos = parkingPath.Peek();
            Vector2 toTarget = targetPos - (Vector2)transform.position;
            float dist = toTarget.magnitude;

            // 노드 도달 판정 (0.12f 이내 도달 시 다음 노드로)
            if (dist <= 0.12f)
            {
                parkingPath.Dequeue();

                // 펍 진입 커브 완료 (첫 번째 노드 통과) 시 깜빡이 소등
                if (hasTriggeredBlinker)
                {
                    StopBlinker();
                    hasTriggeredBlinker = false;
                }

                // 모든 노드 통과 -> 최종 슬롯 도착 완료
                if (parkingPath.Count == 0)
                {
                    if (currentTargetSpot != null)
                    {
                        transform.position = currentTargetSpot.position;
                        transform.rotation = currentTargetSpot.rotation;
                        currentDirection = transform.up;
                    }
                    if (rb != null) rb.linearVelocity = Vector2.zero;

                    PubParkingManager.Instance.OccupySlot(parkingSlotIndex);
                    StopBlinker();
                    hasTriggeredBlinker = false;

                    ChangeState(CarState.Parked);
                    parkedTimer = Random.Range(10f, 20f);
                    return;
                }

                targetPos = parkingPath.Peek();
                toTarget = targetPos - (Vector2)transform.position;
            }

            // 이동 방향을 향한 부드러운 차체 회전 (핸들을 꺾으며 다가가는 자연스러운 코너링)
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
    }

    private void UpdateParked()
    {
        if (rb != null) rb.linearVelocity = Vector2.zero;
        parkedTimer -= Time.fixedDeltaTime;
        if (parkedTimer <= 0f)
        {
            PubParkingManager.Instance.ReleaseSlot(parkingSlotIndex);

            if (PubParkingManager.Instance.exitNode != null)
            {
                parkingPath.Clear();
                // 1. 현재 주차 위치 -> 슬롯 앞 진입 대기 지점 (Aisle)
                parkingPath.Enqueue(new Vector2(transform.position.x, PubParkingManager.Instance.exitNode.position.y));
                // 2. 진입 대기 지점 -> ExitNode (출구 중심점)
                parkingPath.Enqueue(PubParkingManager.Instance.exitNode.position);

                float exitX = PubParkingManager.Instance.exitNode.position.x;
                bool turnLeft = Random.value > 0.5f;
                if (turnLeft)
                {
                    // 좌회전 (동행 차선: y = -0.75f): 잔디/도로 경계를 지나 동행 차선 진입 직전(y ≈ -0.3f)까지 직진 후 90도 회전
                    exitTurnIntent = TurnIntent.TurnLeft;
                    exitLaneDirection = Vector2.right;
                    exitLaneY = -0.75f;
                    parkingPath.Enqueue(new Vector2(exitX, -0.3f));
                    parkingPath.Enqueue(new Vector2(exitX + 3.5f, -0.75f));
                }
                else
                {
                    // 우회전 (서행 차선: y = 1.75f): 좌측 잔디와 도로 경계선을 반쯤 넘은 지점(y ≈ 2.2f)까지 직진 후 90도 회전
                    exitTurnIntent = TurnIntent.TurnRight;
                    exitLaneDirection = Vector2.left;
                    exitLaneY = 1.75f;
                    parkingPath.Enqueue(new Vector2(exitX, 2.2f));
                    parkingPath.Enqueue(new Vector2(exitX - 3.5f, 1.75f));
                }

                hasTriggeredBlinker = false;
                ChangeState(CarState.ExitPub);
            }
            else
            {
                ChangeState(CarState.Drive);
            }
        }
    }

    private void UpdateExitPub()
    {
        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        // 본선 도로 합류 노드로 이동 중일 때 (parkingPath.Count == 1), 깜빡이 작동 및 본선 접근 차량 안전 확인
        if (parkingPath.Count == 1)
        {
            if (!hasTriggeredBlinker)
            {
                StartBlinker(exitTurnIntent);
                hasTriggeredBlinker = true;
            }

            if (!IsRoadClearToMerge(exitLaneDirection, exitLaneY))
            {
                currentSpeed = Mathf.MoveTowards(currentSpeed, 0f, deceleration * Time.fixedDeltaTime);
                if (rb != null) rb.linearVelocity = Vector2.zero;
                return;
            }
        }

        UpdateRadarAndSpeed(pubCorneringSpeed);

        if (currentSpeed <= 0.01f)
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            return;
        }

        if (parkingPath.Count > 0)
        {
            Vector2 targetPos = parkingPath.Peek();
            Vector2 toTarget = targetPos - (Vector2)transform.position;
            float dist = toTarget.magnitude;

            if (dist <= 0.12f)
            {
                parkingPath.Dequeue();

                // 모든 노드 통과 -> 본선 도로 합류 완료
                if (parkingPath.Count == 0)
                {
                    currentDirection = exitLaneDirection;
                    float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0, 0, rotAngle - 90f);
                    if (rb != null) rb.linearVelocity = currentDirection * currentSpeed;

                    StopBlinker();
                    hasTriggeredBlinker = false;
                    hasCrossed = true;

                    ChangeState(CarState.Drive);
                    return;
                }

                targetPos = parkingPath.Peek();
                toTarget = targetPos - (Vector2)transform.position;
            }

            // 이동 방향을 향한 부드러운 차체 회전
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
    }

    private bool IsRoadClearToMerge(Vector2 targetLaneDir, float laneY)
    {
        // 합류하려는 차선(laneY) 상류 5타일 범위의 접근 차량 스캔
        Vector2 scanOrigin = new Vector2(transform.position.x - (targetLaneDir.x * 3.5f), laneY);
        Collider2D[] hits = Physics2D.OverlapCircleAll(scanOrigin, 4.0f);
        foreach (var hit in hits)
        {
            if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
            {
                CarAI oncoming = hit.GetComponent<CarAI>();
                if (oncoming != null && oncoming.currentState == CarState.Drive)
                {
                    // 합류 방향과 같은 방향으로 주행 중인 차량이 다가오고 있다면 대기
                    if (Vector2.Dot(oncoming.currentDirection, targetLaneDir) > 0.5f)
                    {
                        return false; 
                    }
                }
            }
        }
        return true;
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
