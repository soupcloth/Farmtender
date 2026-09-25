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
    public Vector2 spawnDirection;
    public Vector2 currentDirection = Vector2.up;
    public TurnIntent intent = TurnIntent.Straight;
    private bool isObstacleDetected = false;
    private float currentEffectiveRadarDist = 5.0f;

    public bool isWaitingAtIntersection = false;
    public float waitTimer = 0f;
    private bool hasCrossed = false; 
    private bool isRegistered = false;

    public enum CarState { Drive, WaitIntersection, Turn, EnterPub, Parked, ExitPub }
    public CarState currentState = CarState.Drive;
    
    [Header("Pub Parking")]
    public bool isCustomerCar = false;
    private int parkingSlotIndex = -1;
    private Transform currentTargetSpot;
    private float parkedTimer = 0f;
    private bool isInitialized = false;
    private Queue<Vector2> parkingPath = new Queue<Vector2>();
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
    private float brakeDistance = 7.5f; 

    private bool isTurning = false;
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
            
            p2 = p1 + targetDir * 3.5f; 
            
            isTurning = true;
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

    private void UpdateRadarAndSpeed(float maxTargetSpeed, float baseDetectDist, Vector2 moveDir)
    {
        // 3. 상태별 레이더 여유 거리(Margin) 동적 할당
        float effectiveDist = baseDetectDist;
        if (currentState == CarState.Drive)
        {
            effectiveDist = detectionDistance; // 직진 주행 시 넉넉한 기본 감지 거리 (5.0f)
        }
        else if (currentState == CarState.Turn)
        {
            effectiveDist = baseDetectDist * 0.4f; // 회전 코너링 시 40% 수준으로 축소하여 데드락 방지
        }
        else if (currentState == CarState.EnterPub || currentState == CarState.ExitPub)
        {
            effectiveDist = baseDetectDist * 0.5f; // 주차장 진출입 시 50% 수준으로 축소
        }

        currentEffectiveRadarDist = effectiveDist;

        bool shouldStop = false;
        Collider2D blockingTarget = null;
        float minDistance = float.MaxValue;
        
        // 1. 부채꼴(Cone) 레이더: OverlapCircleAll + 진행 방향 기준 각도(±radarConeAngle/2) 판별
        Vector2 origin = (Vector2)transform.position + moveDir * 0.8f;
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, effectiveDist);
        float halfAngle = radarConeAngle / 2f;
        
        foreach (var hit in hits)
        {
            if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
            {
                Vector2 toTarget = ((Vector2)hit.transform.position - (Vector2)transform.position);
                float dist = toTarget.magnitude;
                
                // 정면 시야각(±radarConeAngle/2) 밖의 객체는 제외 (초근접 0.8타일 이내는 무조건 감지)
                if (dist > 0.8f)
                {
                    float angle = Vector2.Angle(moveDir, toTarget);
                    if (angle > halfAngle) continue;
                }

                CarAI otherCar = hit.GetComponent<CarAI>();
                if (otherCar != null)
                {
                    if (otherCar.isWaitingAtIntersection && otherCar.currentDirection != this.currentDirection)
                        continue;
                    if (otherCar.currentState == CarState.Parked)
                        continue;
                    
                    shouldStop = true;
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        blockingTarget = hit;
                    }
                    continue;
                }

                if (hit.CompareTag("Player") || hit.CompareTag("NPC"))
                {
                    shouldStop = true;
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        blockingTarget = hit;
                    }
                    continue;
                }
            }
        }

        isObstacleDetected = shouldStop;

        float targetSpeed = shouldStop ? 0f : maxTargetSpeed;
        float accel = (targetSpeed < currentSpeed) ? (shouldStop ? deceleration : acceleration * 2f) : acceleration;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.fixedDeltaTime);
        
        // 2. 모듈화된 클락션 로직 호출
        CheckAndPlayHonk(shouldStop, blockingTarget);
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

        float distToCenter = Vector2.Distance(transform.position, intersectionCenter);

        if (!hasCrossed && distToCenter <= brakeDistance + 2.5f && !hasTriggeredBlinker)
        {
            StartBlinker(intent);
            hasTriggeredBlinker = true;
        }

        if (showHonkVisualTimer > 0f) showHonkVisualTimer -= Time.fixedDeltaTime;

        if (!hasCrossed && distToCenter <= brakeDistance)
        {
            ChangeState(CarState.WaitIntersection);
            return;
        }

        UpdateRadarAndSpeed(normalSpeed, detectionDistance, currentDirection);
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

        UpdateRadarAndSpeed(normalSpeed * 0.8f, 0.3f, currentDirection);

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
            float pubX = PubParkingManager.Instance.entranceNode.position.x;

            // 서쪽으로 진행(currentDirection.x < -0.5f)하며 펍 입구 동쪽에 위치한 차량 판정
            if (currentDirection.x < -0.5f && transform.position.x > pubX)
            {
                float distToEntrance = transform.position.x - pubX;

                // 1. 입구 전방 2.5타일 거리에서 우측 깜빡이 작동
                if (distToEntrance <= 2.5f && !hasTriggeredBlinker)
                {
                    StartBlinker(TurnIntent.TurnRight); // 서행 차선 기준 우측 북쪽 공터로 진입
                    hasTriggeredBlinker = true;
                }

                // 2. 입구 전방 1.5타일 이내 도달 시 주차 슬롯 예약 및 진입 실행
                if (distToEntrance <= 1.5f)
                {
                    Transform spot;
                    int idx;
                    if (PubParkingManager.Instance.TryReserveSlot(out spot, out idx))
                    {
                        parkingSlotIndex = idx;
                        currentTargetSpot = spot;
                        
                        parkingPath.Clear();
                        parkingPath.Enqueue(new Vector2(pubX, transform.position.y));
                        parkingPath.Enqueue(PubParkingManager.Instance.entranceNode.position);
                        parkingPath.Enqueue(spot.position - (Vector3)spot.up * 2.5f);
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
        UpdateRadarAndSpeed(normalSpeed * 0.4f, 0.5f, currentDirection);

        if (currentSpeed > 0.01f && parkingPath.Count > 0)
        {
            Vector2 targetPos = parkingPath.Peek();
            Vector2 dir = (targetPos - (Vector2)transform.position);
            if (dir.magnitude < 0.5f)
            {
                parkingPath.Dequeue();
                
                if (parkingPath.Count == 0)
                {
                    transform.position = currentTargetSpot.position;
                    transform.rotation = currentTargetSpot.rotation;
                    PubParkingManager.Instance.OccupySlot(parkingSlotIndex);
                    
                    StopBlinker();
                    hasTriggeredBlinker = false;
                    
                    ChangeState(CarState.Parked);
                    parkedTimer = Random.Range(10f, 20f);
                    return;
                }
                targetPos = parkingPath.Peek();
                dir = (targetPos - (Vector2)transform.position);
            }

            if (parkingPath.Count > 0)
            {
                Vector3 newDir = Vector3.RotateTowards(currentDirection, dir.normalized, 5f * Time.fixedDeltaTime, 0f);
                currentDirection = newDir.normalized;
                
                float rotAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, 0, rotAngle - 90f);
                
                rb.linearVelocity = currentDirection * currentSpeed;
            }
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    private void UpdateParked()
    {
        rb.linearVelocity = Vector2.zero;
        parkedTimer -= Time.fixedDeltaTime;
        if (parkedTimer <= 0f)
        {
            PubParkingManager.Instance.ReleaseSlot(parkingSlotIndex);
            
            parkingPath.Clear();
            parkingPath.Enqueue(transform.position - transform.up * 3.5f);
            
            if (PubParkingManager.Instance.exitNode != null)
            {
                Transform exitNode = PubParkingManager.Instance.exitNode;
                parkingPath.Enqueue(exitNode.position); 
                
                bool turnLeft = Random.value > 0.5f; 
                if (turnLeft)
                {
                    intent = (TurnIntent)Random.Range(0, 3);
                    parkingPath.Enqueue(new Vector2(exitNode.position.x, -0.75f)); 
                    parkingPath.Enqueue(new Vector2(exitNode.position.x + 2f, -0.75f)); 
                }
                else
                {
                    parkingPath.Enqueue(new Vector2(exitNode.position.x, 1.75f)); 
                    parkingPath.Enqueue(new Vector2(exitNode.position.x - 2f, 1.75f)); 
                }
            }
            isReversingExit = true;
            hasTriggeredBlinker = false; 
            ChangeState(CarState.ExitPub);
        }
    }

    private void UpdateExitPub()
    {
        if (parkingPath.Count > 0)
        {
            Vector2 targetPos = parkingPath.Peek();
            Vector2 dir = (targetPos - (Vector2)transform.position);

            if (dir.magnitude < 0.5f)
            {
                // 도로 합류 직전 정지(Stop Sign) 및 본선 접근 차량 확인
                if (parkingPath.Count == 1)
                {
                    Vector2 targetLaneDir = (Mathf.Abs(dir.x) > Mathf.Abs(dir.y))
                        ? new Vector2(Mathf.Sign(dir.x), 0)
                        : new Vector2(0, Mathf.Sign(dir.y));

                    if (!IsRoadClearToMerge(targetLaneDir, targetPos.y))
                    {
                        currentSpeed = 0f;
                        rb.linearVelocity = Vector2.zero;
                        return; // 본선에 차가 지나갈 때까지 대기
                    }
                }

                parkingPath.Dequeue();
                
                if (parkingPath.Count == 2 && !hasTriggeredBlinker)
                {
                    Vector2 nextTarget = parkingPath.Peek();
                    if (nextTarget.y < 0f) StartBlinker(TurnIntent.TurnLeft);
                    else StartBlinker(TurnIntent.TurnRight);
                    hasTriggeredBlinker = true;
                }
                
                isReversingExit = false;

                if (parkingPath.Count == 0)
                {
                    if (Mathf.Abs(currentDirection.x) > Mathf.Abs(currentDirection.y))
                        currentDirection = new Vector2(Mathf.Sign(currentDirection.x), 0);
                    else
                        currentDirection = new Vector2(0, Mathf.Sign(currentDirection.y));
                        
                    transform.up = currentDirection;
                    StopBlinker();
                    hasTriggeredBlinker = false; 
                    ChangeState(CarState.Drive);
                    return;
                }
                targetPos = parkingPath.Peek();
                dir = (targetPos - (Vector2)transform.position);
            }

            Vector2 moveDir = isReversingExit ? -((Vector2)transform.up) : currentDirection;
            float maxSpeed = isReversingExit ? normalSpeed * 0.4f : normalSpeed * 0.7f;
            UpdateRadarAndSpeed(maxSpeed, 0.5f, moveDir);

            if (currentSpeed > 0.01f)
            {
                if (!isReversingExit)
                {
                    Vector3 newDir = Vector3.RotateTowards(currentDirection, dir.normalized, 5f * Time.fixedDeltaTime, 0f);
                    currentDirection = newDir.normalized;
                    transform.up = currentDirection;
                }

                rb.linearVelocity = moveDir * currentSpeed;
            }
            else
            {
                rb.linearVelocity = Vector2.zero;
            }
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

        // 2. 부채꼴(Cone) 레이더 시각화 (감지 시 빨간색, 정상 시 녹색)
        Gizmos.color = isObstacleDetected ? Color.red : Color.green;
        Vector2 origin = (Vector2)transform.position + currentDirection * 0.8f;
        float halfAngle = radarConeAngle / 2f;
        
        float baseAngle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
        float leftAngle = (baseAngle + halfAngle) * Mathf.Deg2Rad;
        float rightAngle = (baseAngle - halfAngle) * Mathf.Deg2Rad;
        
        Vector2 leftDir = new Vector2(Mathf.Cos(leftAngle), Mathf.Sin(leftAngle));
        Vector2 rightDir = new Vector2(Mathf.Cos(rightAngle), Mathf.Sin(rightAngle));
        
        Vector2 leftPoint = origin + leftDir * currentEffectiveRadarDist;
        Vector2 rightPoint = origin + rightDir * currentEffectiveRadarDist;
        Vector2 centerPoint = origin + currentDirection * currentEffectiveRadarDist;
        
        // 부채꼴 좌우 경계선 및 호(Arc) 연결선 그리기
        Gizmos.DrawLine(origin, leftPoint);
        Gizmos.DrawLine(origin, rightPoint);
        Gizmos.DrawLine(leftPoint, centerPoint);
        Gizmos.DrawLine(centerPoint, rightPoint);
    }
}
