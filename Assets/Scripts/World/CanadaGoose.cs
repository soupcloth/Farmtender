using UnityEngine;
using System.Collections;

public class CanadaGoose : MonoBehaviour, IHonkListener, IInteractable
{
    public enum GooseState { Wander, Rest, ReturnToLeader, Flee, Interacting }
    private GooseState currentState = GooseState.Wander;

    private enum RestType { Idle, Pecking, Sitting }
    private RestType currentRestType = RestType.Idle;

    public CanadaGoose leader; 

    public float walkSpeed = 2f;
    public float runSpeed = 6f;
    public float wanderRadius = 4f;
    public float maxFollowDistance = 5.0f; 

    private Vector2 targetPosition;
    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Color originalColor;
    private Vector3 originalScale;

    private GameObject interactTarget;
    private Vector2 interactTargetPos;
    private bool isAttacking = false;

    private float stateTimer = 0f;
    private float walkTimer = 0f;

    private Vector2 stuckLastPos;
    private float stuckTimer = 0f;

    public Vector2 flockAnchor;
    public Vector2[] waypoints; 
    private int currentWaypointIndex = 0;

    public LayerMask roadLayerMask; 
    private bool avoidRoad = false;
    private float avoidRoadTimer = 0f;

    // Flee specific
    private bool isFleeBouncing = false;
    private float bounceProgress = 0f;
    private float fleeRestTimer = 0f;

    // Anchor Drift timer
    private float anchorDriftTimer = 0f;

    // Sense Tick cached variables
    private GameObject cachedPlayer;
    private bool isPlayerInRange = false;
    private Vector2 cachedAvoidanceDir = Vector2.zero;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        originalScale = transform.localScale;
        
        flockAnchor = transform.position;
        stuckLastPos = transform.position;
        
        ChangeState(GooseState.Wander);
        StartCoroutine(SenseTickRoutine());
    }

    private void ChangeState(GooseState newState)
    {
        currentState = newState;
        
        if (sr != null) 
        {
            sr.color = originalColor;
            transform.localScale = originalScale;
        }

        switch(currentState)
        {
            case GooseState.Wander:
                PickNewWanderTarget();
                walkTimer = Random.Range(3f, 6f);
                break;
            case GooseState.Rest:
                rb.linearVelocity = Vector2.zero;
                stateTimer = Random.Range(2f, 5f);
                currentRestType = (RestType)Random.Range(0, 3);
                break;
            case GooseState.ReturnToLeader:
                // ReturnToLeader ignores road temporarily
                avoidRoad = false; 
                break;
            case GooseState.Flee:
                stateTimer = Random.Range(1.5f, 2.5f);
                fleeRestTimer = Random.Range(3f, 5f);
                isFleeBouncing = true;
                bounceProgress = 0f;
                avoidRoad = true;
                avoidRoadTimer = 15f;
                if (sr != null) sr.color = Color.cyan;
                break;
            case GooseState.Interacting:
                stateTimer = 4f;
                avoidRoad = true;
                avoidRoadTimer = 15f;
                
                if (Random.value > 0.5f)
                {
                    isAttacking = true;
                    if (sr != null) sr.color = Color.red;
                }
                else
                {
                    isAttacking = false;
                    ChangeState(GooseState.Flee);
                }
                break;
        }
    }

    private IEnumerator SenseTickRoutine()
    {
        var wait = new WaitForSeconds(0.2f);
        while (true)
        {
            // 1. 대장과의 거리 (하드 테더) 감지
            if (leader != null && currentState != GooseState.Flee && currentState != GooseState.Interacting && currentState != GooseState.ReturnToLeader)
            {
                if (Vector2.Distance(transform.position, leader.transform.position) > maxFollowDistance)
                {
                    ChangeState(GooseState.ReturnToLeader);
                }
            }

            // 2. 플레이어 참조 캐싱 및 상호작용 거리 감지
            if (cachedPlayer == null)
            {
                cachedPlayer = GameObject.FindGameObjectWithTag("Player");
            }
            if (cachedPlayer != null)
            {
                isPlayerInRange = Vector2.Distance(transform.position, cachedPlayer.transform.position) <= 1.5f;
            }
            else
            {
                isPlayerInRange = false;
            }

            // 3. 군집 앵커(Flock Anchor) 이동 갱신
            if (currentState == GooseState.Wander || currentState == GooseState.Rest)
            {
                anchorDriftTimer -= 0.2f;
                if (anchorDriftTimer <= 0)
                {
                    if (waypoints != null && waypoints.Length > 0)
                    {
                        flockAnchor = waypoints[currentWaypointIndex];
                        if (Vector2.Distance(transform.position, flockAnchor) < 2.0f)
                        {
                            currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;
                        }
                        anchorDriftTimer = Random.Range(2f, 4f);
                    }
                    else
                    {
                        flockAnchor += Random.insideUnitCircle * 4f;
                        anchorDriftTimer = Random.Range(4f, 8f);
                    }
                }
            }

            // 4. 장애물 회피 방향(Avoidance) 주기적 연산 (0.2초 틱)
            Vector2 desiredDir = Vector2.zero;
            if (currentState == GooseState.Wander)
            {
                desiredDir = (targetPosition - (Vector2)transform.position).normalized;
            }
            else if (currentState == GooseState.ReturnToLeader && leader != null)
            {
                desiredDir = ((Vector2)leader.transform.position - (Vector2)transform.position).normalized;
            }
            else if (currentState == GooseState.Flee)
            {
                Vector2 currentTargetPos = interactTarget != null ? (Vector2)interactTarget.transform.position : interactTargetPos;
                desiredDir = ((Vector2)transform.position - currentTargetPos).normalized;
            }
            else if (currentState == GooseState.Interacting && isAttacking)
            {
                Vector2 currentTargetPos = interactTarget != null ? (Vector2)interactTarget.transform.position : interactTargetPos;
                desiredDir = (currentTargetPos - (Vector2)transform.position).normalized;
            }

            if (desiredDir != Vector2.zero)
            {
                cachedAvoidanceDir = CalculateAvoidance(desiredDir);
            }
            else
            {
                cachedAvoidanceDir = Vector2.zero;
            }

            yield return wait;
        }
    }

    private Vector2 CalculateAvoidance(Vector2 moveDir)
    {
        int mask = LayerMask.GetMask("Default");
        bool hitForward = Physics2D.Raycast(transform.position, moveDir, 1.0f, mask);
        Vector2 leftDir = (Vector2)(Quaternion.Euler(0, 0, 30) * moveDir);
        bool hitLeft = Physics2D.Raycast(transform.position, leftDir, 1.0f, mask);
        Vector2 rightDir = (Vector2)(Quaternion.Euler(0, 0, -30) * moveDir);
        bool hitRight = Physics2D.Raycast(transform.position, rightDir, 1.0f, mask);

        if (hitForward || hitLeft || hitRight)
        {
            return GetAvoidanceDirection(moveDir);
        }
        return moveDir;
    }

    void FixedUpdate()
    {
        if (avoidRoadTimer > 0)
        {
            avoidRoadTimer -= Time.fixedDeltaTime;
            if (avoidRoadTimer <= 0) avoidRoad = false;
        }

        switch (currentState)
        {
            case GooseState.Wander: UpdateWander(); break;
            case GooseState.Rest: UpdateRest(); break;
            case GooseState.ReturnToLeader: UpdateReturnToLeader(); break;
            case GooseState.Flee: UpdateFlee(); break;
            case GooseState.Interacting: UpdateInteracting(); break;
        }
    }

    private void UpdateWander()
    {
        if (Vector2.Distance(transform.position, targetPosition) < 0.2f)
        {
            ChangeState(GooseState.Rest);
            return;
        }

        walkTimer -= Time.fixedDeltaTime;
        if (walkTimer <= 0)
        {
            ChangeState(GooseState.Rest);
            return;
        }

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

        Vector2 moveDir = cachedAvoidanceDir != Vector2.zero 
            ? cachedAvoidanceDir 
            : (targetPosition - (Vector2)transform.position).normalized;

        float speed = walkSpeed;
        if (leader != null && Vector2.Distance(targetPosition, leader.transform.position) <= 1.0f)
        {
            speed = walkSpeed * 2.5f;
        }

        rb.linearVelocity = moveDir * speed;
    }

    private void UpdateRest()
    {
        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0)
        {
            ChangeState(GooseState.Wander);
            return;
        }
        
        if (currentRestType == RestType.Pecking)
        {
            if (Mathf.PingPong(Time.time * 5f, 1f) > 0.5f) transform.localScale = new Vector3(originalScale.x, originalScale.y * 0.8f, originalScale.z);
            else transform.localScale = originalScale;
        }
    }

    private void UpdateReturnToLeader()
    {
        if (leader == null) 
        {
            ChangeState(GooseState.Wander);
            return;
        }

        Vector2 moveDir = cachedAvoidanceDir != Vector2.zero 
            ? cachedAvoidanceDir 
            : ((Vector2)leader.transform.position - (Vector2)transform.position).normalized;

        rb.linearVelocity = moveDir * runSpeed;

        if (Vector2.Distance(transform.position, leader.transform.position) <= maxFollowDistance - 1.0f)
        {
            ChangeState(GooseState.Wander);
        }
    }

    private void UpdateFlee()
    {
        if (isFleeBouncing)
        {
            bounceProgress += Time.fixedDeltaTime * 15f; 
            if (bounceProgress >= Mathf.PI)
            {
                bounceProgress = 0f;
                isFleeBouncing = false;
                transform.localScale = originalScale;
            }
            else
            {
                float bounce = Mathf.Sin(bounceProgress) * 0.5f;
                transform.localScale = originalScale + new Vector3(0, bounce, 0);
            }
        }
        
        if (stateTimer > 0)
        {
            stateTimer -= Time.fixedDeltaTime;
            Vector2 currentTargetPos = interactTarget != null ? (Vector2)interactTarget.transform.position : interactTargetPos;
            Vector2 dir = cachedAvoidanceDir != Vector2.zero 
                ? cachedAvoidanceDir 
                : ((Vector2)transform.position - currentTargetPos).normalized;

            rb.linearVelocity = dir * runSpeed;

            if (stateTimer <= 0)
            {
                rb.linearVelocity = Vector2.zero;
            }
        }
        else 
        {
            fleeRestTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = Vector2.zero;
            if (fleeRestTimer <= 0)
            {
                flockAnchor = transform.position;
                ChangeState(GooseState.Wander);
            }
        }
    }

    private void UpdateInteracting()
    {
        if (interactTarget == null && interactTargetPos == Vector2.zero) 
        {
            ChangeState(GooseState.Wander);
            return;
        }
        
        if (isAttacking)
        {
            Vector2 currentTargetPos = interactTarget != null ? (Vector2)interactTarget.transform.position : interactTargetPos;
            Vector2 dir = cachedAvoidanceDir != Vector2.zero 
                ? cachedAvoidanceDir 
                : (currentTargetPos - (Vector2)transform.position).normalized;

            rb.linearVelocity = dir * runSpeed;

            stateTimer -= Time.fixedDeltaTime;
            if (stateTimer <= 0)
            {
                ChangeState(GooseState.Wander);
            }
        }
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

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.E) && isPlayerInRange && cachedPlayer != null)
        {
            Interact(cachedPlayer);
        }
    }

    public string GetPromptText()
    {
        string text = (LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English) ? "Interact Goose" : "구스 건드리기";
        return $"[E] {text}";
    }

    public void Interact(GameObject player)
    {
        interactTarget = player;
        interactTargetPos = player.transform.position;
        ChangeState(GooseState.Interacting);
    }

    public void OnHeardHonk(Vector2 honkerPosition)
    {
        interactTarget = null;
        interactTargetPos = honkerPosition;
        ChangeState(GooseState.Flee);
    }
}
