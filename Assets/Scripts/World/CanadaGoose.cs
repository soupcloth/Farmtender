using UnityEngine;
using System.Collections;

public class CanadaGoose : MonoBehaviour, IInteractable
{
    private enum GooseState { Wandering, Resting, Attacking, Fleeing, ThreateningCar, ReturnToLeader }
    private enum RestType { Idle, Pecking, Sitting }
    
    private GooseState currentState = GooseState.Wandering;
    private RestType currentRestType = RestType.Idle;

    public CanadaGoose leader; // 대장 구스 (자신이 대장이면 null)

    public float walkSpeed = 2f;
    public float runSpeed = 6f;
    public float wanderRadius = 4f;
    public float maxFollowDistance = 5.0f; // 대장과의 최대 허용 거리 (하드 테더링)

    private Vector2 targetPosition;
    private Rigidbody2D rb;
    private GameObject interactTarget;
    private Vector2 interactTargetPos;
    private bool isInteractingWithPlayer = false;
    private float stateTimer = 0f;
    private float walkTimer = 0f; // 걷기 타임아웃
    private SpriteRenderer sr;
    private Color originalColor;
    private Vector3 originalScale;

    private Vector2 stuckLastPos;
    private float stuckTimer = 0f;

    public Vector2 flockAnchor; // 무리 기준점
    public Vector2[] waypoints; // 순찰 경로
    private int currentWaypointIndex = 0;

    public LayerMask roadLayerMask; // 도로 타일맵/오브젝트 레이어 마스크
    private bool avoidRoad = false;
    private float avoidRoadTimer = 0f;
    private float returnToLeaderTimer = 0f;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        originalScale = transform.localScale;
        
        flockAnchor = transform.position;
        stuckLastPos = transform.position;
        
        ResetToWander();
        StartCoroutine(AnchorDriftRoutine());
    }

    void FixedUpdate()
    {
        CheckForCars();

        if (avoidRoadTimer > 0)
        {
            avoidRoadTimer -= Time.fixedDeltaTime;
            if (avoidRoadTimer <= 0) avoidRoad = false;
        }

        // 대장 강제 회수 로직 (Hard Tether)
        if (leader != null && 
            currentState != GooseState.Attacking && 
            currentState != GooseState.Fleeing && 
            currentState != GooseState.ThreateningCar && 
            currentState != GooseState.ReturnToLeader)
        {
            if (Vector2.Distance(transform.position, leader.transform.position) > maxFollowDistance)
            {
                StartReturningToLeader();
                return;
            }
        }

        switch (currentState)
        {
            case GooseState.Wandering:
                WanderBehavior();
                break;
            case GooseState.Resting:
                RestBehavior();
                break;
            case GooseState.Attacking:
                AttackBehavior();
                break;
            case GooseState.Fleeing:
                FleeBehavior();
                break;
            case GooseState.ThreateningCar:
                ThreatenCarBehavior();
                break;
            case GooseState.ReturnToLeader:
                ReturnToLeaderBehavior();
                break;
        }
    }

    void CheckForCars()
    {
        if (currentState == GooseState.ThreateningCar || currentState == GooseState.Attacking || currentState == GooseState.Fleeing)
            return;

        int mask = LayerMask.GetMask("Default");
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 2.0f, mask);
        foreach (var hit in hits)
        {
            // 차인지 확인
            if (hit.GetComponent<CarAI>() != null || hit.name.Contains("Car"))
            {
                ReactToCar(hit.gameObject, hit.transform.position);
                break;
            }
        }
    }

    public void OnHeardCarHonk(Vector2 carPos)
    {
        // 빵 소리 반응: 플레이어 상호작용 중이 아니면 무조건 재반응
        ReactToCar(null, carPos);
    }

    private void ReactToCar(GameObject car, Vector2 carPos)
    {
        if (isInteractingWithPlayer) return;

        interactTarget = car;
        interactTargetPos = carPos;
        stateTimer = Random.Range(2.5f, 4f);
        rb.linearVelocity = Vector2.zero;

        StopAllCoroutines();
        StartCoroutine(AnchorDriftRoutine()); 

        float rand = Random.value;
        if (rand < 0.33f)
        {
            // 1) 제자리 지랄하기 (위협)
            currentState = GooseState.ThreateningCar;
            StartCoroutine(ThreatAnimationRoutine());
            Vector2 dirFromCar = ((Vector2)transform.position - carPos).normalized;
            targetPosition = (Vector2)transform.position - dirFromCar * 0.5f;
        }
        else if (rand < 0.66f)
        {
            // 2) 차량 쫓아가기 (돌진)
            currentState = GooseState.Attacking;
            if (sr != null) sr.color = Color.red;
        }
        else
        {
            // 3) 차량 피해 도망가기 (회피)
            currentState = GooseState.Fleeing;
            if (sr != null) sr.color = Color.cyan;
        }
    }

    IEnumerator ThreatAnimationRoutine()
    {
        while (currentState == GooseState.ThreateningCar)
        {
            transform.localScale = originalScale + new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), 0);
            yield return new WaitForSeconds(0.05f);
        }
        transform.localScale = originalScale;
    }

    void ThreatenCarBehavior()
    {
        bool hasTargetObj = interactTarget != null;
        Vector2 currentTargetPos = hasTargetObj ? (Vector2)interactTarget.transform.position : interactTargetPos;

        if (!hasTargetObj || Vector2.Distance(transform.position, currentTargetPos) > 2.5f)
        {
            if (stateTimer <= 0)
            {
                avoidRoad = true;
                avoidRoadTimer = 15f;
                ResetToWander(); // 위협 후 도로를 벗어나도록 배회 상태로 복귀
                return;
            }
        }
        
        stateTimer -= Time.fixedDeltaTime;

        if (Vector2.Distance(transform.position, targetPosition) > 0.1f)
        {
            Vector2 dir = (targetPosition - (Vector2)transform.position).normalized;
            rb.linearVelocity = dir * (walkSpeed * 2.0f);
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    void StartReturningToLeader()
    {
        currentState = GooseState.ReturnToLeader;
        returnToLeaderTimer = 0f;
        
        StopAllCoroutines(); // 휴식/위협 등 진행 중인 동작 강제 캔슬
        StartCoroutine(AnchorDriftRoutine()); // 코루틴 재개
        
        transform.localScale = originalScale;
        stuckLastPos = transform.position;
        stuckTimer = 0f;
    }

    void ReturnToLeaderBehavior()
    {
        if (leader == null)
        {
            ResetToWander();
            return;
        }

        float dist = Vector2.Distance(transform.position, leader.transform.position);
        
        // 1. 합류 완료
        if (dist <= 2.0f)
        {
            StartResting();
            return;
        }

        returnToLeaderTimer += Time.fixedDeltaTime;

        // 2. 끼임 방지 (4초 타임아웃 시 대장 곁으로 텔레포트 보정)
        if (returnToLeaderTimer > 4.0f)
        {
            transform.position = (Vector2)leader.transform.position + Random.insideUnitCircle * 1.5f;
            StartResting();
            return;
        }

        // 3. 목적지를 대장 위치로 직접 지정 (도로 기피 등 PickNewWanderTarget 필터 무시)
        targetPosition = leader.transform.position;
        Vector2 moveDir = (targetPosition - (Vector2)transform.position).normalized;

        int mask = LayerMask.GetMask("Default");
        bool hitForward = Physics2D.Raycast(transform.position, moveDir, 1.0f, mask);
        Vector2 leftDir = (Vector2)(Quaternion.Euler(0, 0, 30) * moveDir);
        bool hitLeft = Physics2D.Raycast(transform.position, leftDir, 1.0f, mask);
        Vector2 rightDir = (Vector2)(Quaternion.Euler(0, 0, -30) * moveDir);
        bool hitRight = Physics2D.Raycast(transform.position, rightDir, 1.0f, mask);

        if (hitForward || hitLeft || hitRight)
        {
            RaycastHit2D hitCheck = Physics2D.Raycast(transform.position, moveDir, 0.6f, mask);
            if (hitCheck.collider != null && !hitCheck.collider.isTrigger)
            {
                rb.linearVelocity = Vector2.zero;
                moveDir = GetAvoidanceDirection(moveDir);
            }
        }

        // 종종걸음 (2.5배속)
        rb.linearVelocity = moveDir * (walkSpeed * 2.5f);
    }

    void StartResting()
    {
        currentState = GooseState.Resting;
        rb.linearVelocity = Vector2.zero;
        transform.localScale = originalScale;

        float r = Random.value;
        if (r < 0.3f)
        {
            currentRestType = RestType.Idle;
            stateTimer = Random.Range(3f, 4f);
        }
        else if (r < 0.6f)
        {
            currentRestType = RestType.Pecking;
            stateTimer = Random.Range(3f, 5f);
            StartCoroutine(PeckRoutine());
        }
        else
        {
            currentRestType = RestType.Sitting;
            stateTimer = Random.Range(6f, 10f);
            StartCoroutine(SitRoutine());
        }
    }

    IEnumerator PeckRoutine()
    {
        while (currentState == GooseState.Resting && currentRestType == RestType.Pecking)
        {
            transform.localScale = new Vector3(originalScale.x, originalScale.y * 0.85f, originalScale.z);
            yield return new WaitForSeconds(0.2f);
            transform.localScale = originalScale;
            yield return new WaitForSeconds(0.5f);
        }
        transform.localScale = originalScale;
    }

    IEnumerator SitRoutine()
    {
        transform.localScale = new Vector3(originalScale.x * 1.1f, originalScale.y * 0.7f, originalScale.z);
        while (currentState == GooseState.Resting && currentRestType == RestType.Sitting)
        {
            yield return null;
        }
        transform.localScale = originalScale;
    }

    void RestBehavior()
    {
        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0)
        {
            if (leader != null && Vector2.Distance(transform.position, leader.transform.position) > wanderRadius)
            {
                targetPosition = (Vector2)leader.transform.position + Random.insideUnitCircle * 0.5f;
            }
            else
            {
                PickNewWanderTarget();
            }
            currentState = GooseState.Wandering;
            walkTimer = 4f;
            stuckTimer = 0f;
            stuckLastPos = transform.position;
            transform.localScale = originalScale;
        }
    }

    void WanderBehavior()
    {
        if (Vector2.Distance(transform.position, targetPosition) < 0.2f)
        {
            StartResting();
            return;
        }

        walkTimer -= Time.fixedDeltaTime;
        if (walkTimer <= 0)
        {
            StartResting();
            return;
        }

        // 끼임 탈출 로직
        if (Vector2.Distance(transform.position, stuckLastPos) < 0.05f)
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer > 2.0f)
            {
                Vector2 currentDir = (targetPosition - (Vector2)transform.position).normalized;
                targetPosition = (Vector2)transform.position - currentDir * 2.0f;
                stuckTimer = 0f;
                walkTimer = 4f;
            }
        }
        else
        {
            stuckLastPos = transform.position;
            stuckTimer = 0f;
        }

        Vector2 moveDir = (targetPosition - (Vector2)transform.position).normalized;

        // 3방향 레이더
        int mask = LayerMask.GetMask("Default");
        bool hitForward = Physics2D.Raycast(transform.position, moveDir, 1.0f, mask);
        Vector2 leftDir = (Vector2)(Quaternion.Euler(0, 0, 30) * moveDir);
        bool hitLeft = Physics2D.Raycast(transform.position, leftDir, 1.0f, mask);
        Vector2 rightDir = (Vector2)(Quaternion.Euler(0, 0, -30) * moveDir);
        bool hitRight = Physics2D.Raycast(transform.position, rightDir, 1.0f, mask);

        if (hitForward || hitLeft || hitRight)
        {
            RaycastHit2D hitCheck = Physics2D.Raycast(transform.position, moveDir, 0.6f, mask);
            if (hitCheck.collider != null && !hitCheck.collider.isTrigger)
            {
                rb.linearVelocity = Vector2.zero;
                moveDir = GetAvoidanceDirection(moveDir);
            }
        }

        float speed = walkSpeed;
        if (leader != null && Vector2.Distance(targetPosition, leader.transform.position) <= 1.0f)
        {
            speed = walkSpeed * 2.5f;
        }

        rb.linearVelocity = moveDir * speed;
    }

    Vector2 GetAvoidanceDirection(Vector2 desiredDir)
    {
        int mask = LayerMask.GetMask("Default");
        RaycastHit2D hit = Physics2D.CircleCast(transform.position, 0.4f, desiredDir, 0.6f, mask);

        if (hit.collider != null && !hit.collider.isTrigger)
        {
            Vector2 tangentA = new Vector2(-hit.normal.y, hit.normal.x);
            Vector2 tangentB = new Vector2(hit.normal.y, -hit.normal.x);

            if (Vector2.Dot(tangentA, desiredDir) > Vector2.Dot(tangentB, desiredDir))
                return tangentA;
            else
                return tangentB;
        }
        return desiredDir;
    }

    void PickNewWanderTarget()
    {
        Vector2 center = (leader != null) ? (Vector2)leader.transform.position : flockAnchor;
        
        int mask = LayerMask.GetMask("Default");
        int maxAttempts = avoidRoad ? 5 : 3;

        for (int i = 0; i < maxAttempts; i++)
        {
            Vector2 randomOffset = Random.insideUnitCircle * wanderRadius;
            Vector2 candidatePos = center + randomOffset;

            Collider2D col = Physics2D.OverlapCircle(candidatePos, 0.5f, mask);
            
            bool isRoad = false;
            if (avoidRoad && roadLayerMask != 0)
            {
                Collider2D roadCol = Physics2D.OverlapCircle(candidatePos, 0.4f, roadLayerMask);
                if (roadCol != null && !roadCol.isTrigger) isRoad = true;
            }

            if ((col == null || col.isTrigger) && !isRoad)
            {
                targetPosition = candidatePos;
                return;
            }
        }
        targetPosition = transform.position;
    }

    void AttackBehavior()
    {
        if (interactTarget == null && interactTargetPos == Vector2.zero) 
        {
            avoidRoad = true;
            avoidRoadTimer = 15f;
            ResetToWander();
            return;
        }
        
        Vector2 currentTargetPos = interactTarget != null ? (Vector2)interactTarget.transform.position : interactTargetPos;
        Vector2 dir = (currentTargetPos - (Vector2)transform.position).normalized;
        dir = GetAvoidanceDirection(dir);
        rb.linearVelocity = dir * runSpeed;

        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0)
        {
            avoidRoad = true;
            avoidRoadTimer = 15f;
            ResetToWander();
        }
    }

    void FleeBehavior()
    {
        if (interactTarget == null && interactTargetPos == Vector2.zero)
        {
            avoidRoad = true;
            avoidRoadTimer = 15f;
            ResetToWander();
            return;
        }

        Vector2 currentTargetPos = interactTarget != null ? (Vector2)interactTarget.transform.position : interactTargetPos;
        Vector2 dir = ((Vector2)transform.position - currentTargetPos).normalized;
        dir = GetAvoidanceDirection(dir);
        rb.linearVelocity = dir * runSpeed;

        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0)
        {
            avoidRoad = true;
            avoidRoadTimer = 15f;
            ResetToWander();
        }
    }

    void ResetToWander()
    {
        currentState = GooseState.Wandering;
        isInteractingWithPlayer = false;
        interactTarget = null;
        interactTargetPos = Vector2.zero;
        PickNewWanderTarget();
        if (sr != null) sr.color = originalColor;
        transform.localScale = originalScale;
    }

    IEnumerator AnchorDriftRoutine()
    {
        while (true)
        {
            if (currentState == GooseState.Wandering || currentState == GooseState.Resting)
            {
                if (waypoints != null && waypoints.Length > 0)
                {
                    flockAnchor = waypoints[currentWaypointIndex];
                    if (Vector2.Distance(transform.position, flockAnchor) < 2.0f)
                    {
                        currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
                    }
                    if (currentState == GooseState.Wandering) PickNewWanderTarget();
                    yield return new WaitForSeconds(Random.Range(2f, 4f));
                }
                else
                {
                    Vector2 drift = Random.insideUnitCircle * 4f;
                    flockAnchor += drift;
                    if (currentState == GooseState.Wandering) PickNewWanderTarget();
                    yield return new WaitForSeconds(Random.Range(4f, 8f));
                }
            }
            else
            {
                yield return new WaitForSeconds(1f);
            }
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && Vector2.Distance(transform.position, player.transform.position) <= 1.5f)
            {
                Interact(player);
            }
        }
    }

    public string GetPromptText()
    {
        return "[E] 구스 건드리기";
    }

    public void Interact(GameObject player)
    {
        // 최상위 인터럽트: 현재 상태 무시
        interactTarget = player;
        isInteractingWithPlayer = true;
        stateTimer = 4f;

        StopAllCoroutines();
        StartCoroutine(AnchorDriftRoutine());

        if (Random.value > 0.5f)
        {
            currentState = GooseState.Attacking;
            if (sr != null) sr.color = Color.red;
        }
        else
        {
            currentState = GooseState.Fleeing;
            if (sr != null) sr.color = Color.cyan;
        }
    }
}
