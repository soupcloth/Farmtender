using UnityEngine;
using System.Collections;

public class CanadaGoose : MonoBehaviour, IInteractable
{
    private enum GooseState { Wandering, Attacking, Fleeing }
    private GooseState currentState = GooseState.Wandering;

    public CanadaGoose leader; // 대장 구스 (자신이 대장이면 null)

    public float walkSpeed = 2f;
    public float runSpeed = 6f;
    public float wanderRadius = 4f;

    private Vector2 targetPosition;
    private Rigidbody2D rb;
    private GameObject playerTarget;
    private float stateTimer = 0f;
    private SpriteRenderer sr;
    private Color originalColor;

    public Vector2 flockAnchor; // 기러기 무리가 머무는 기준점 (대장만 갱신)

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        
        flockAnchor = transform.position;
        PickNewWanderTarget();
        StartCoroutine(AnchorDriftRoutine());
    }

    void FixedUpdate()
    {
        switch (currentState)
        {
            case GooseState.Wandering:
                WanderBehavior();
                break;
            case GooseState.Attacking:
                AttackBehavior();
                break;
            case GooseState.Fleeing:
                FleeBehavior();
                break;
        }
    }

    void WanderBehavior()
    {
        // 쫄따구인데 대장과 너무 멀어지면 대장 쪽으로 다이렉트로 뛰어감 (프레임마다 랜덤 갱신 금지)
        if (leader != null && Vector2.Distance(transform.position, leader.transform.position) > wanderRadius * 1.2f)
        {
            Vector2 dirToLeader = ((Vector2)leader.transform.position - (Vector2)transform.position).normalized;
            rb.linearVelocity = dirToLeader * (walkSpeed * 2.0f); // 2배속으로 빠르게 합류
            return;
        }

        if (Vector2.Distance(transform.position, targetPosition) < 0.2f)
        {
            stateTimer -= Time.fixedDeltaTime;
            if (stateTimer <= 0)
            {
                PickNewWanderTarget();
                stateTimer = Random.Range(1f, 3f); // 다음 이동까지 1~3초 대기
            }
            rb.linearVelocity = Vector2.zero;
        }
        else
        {
            Vector2 dir = (targetPosition - (Vector2)transform.position).normalized;
            rb.linearVelocity = dir * walkSpeed;
        }
    }

    void AttackBehavior()
    {
        if (playerTarget == null) 
        {
            ResetToWander();
            return;
        }
        
        // 플레이어를 향해 맹렬히 돌진
        Vector2 dir = ((Vector2)playerTarget.transform.position - (Vector2)transform.position).normalized;
        rb.linearVelocity = dir * runSpeed;

        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0)
        {
            ResetToWander();
        }
    }

    void FleeBehavior()
    {
        if (playerTarget == null)
        {
            ResetToWander();
            return;
        }

        // 플레이어 반대 방향으로 도망
        Vector2 dir = ((Vector2)transform.position - (Vector2)playerTarget.transform.position).normalized;
        rb.linearVelocity = dir * runSpeed;

        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0)
        {
            ResetToWander();
        }
    }

    void PickNewWanderTarget()
    {
        // 대장이 있으면 대장 주변을, 자신이 대장이면 flockAnchor 주변을 탐색
        Vector2 center = (leader != null) ? (Vector2)leader.transform.position : flockAnchor;
        Vector2 randomOffset = Random.insideUnitCircle * wanderRadius;
        targetPosition = center + randomOffset;
    }

    void ResetToWander()
    {
        currentState = GooseState.Wandering;
        PickNewWanderTarget();
        if (sr != null) sr.color = originalColor; 
    }

    IEnumerator AnchorDriftRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(4f, 8f));
            if (currentState == GooseState.Wandering && leader == null)
            {
                // 대장만 무리의 중심점(flockAnchor)을 이동시켜 전체를 이끎
                Vector2 drift = Random.insideUnitCircle * 4f;
                flockAnchor += drift;
                PickNewWanderTarget();
            }
        }
    }

    public string GetPromptText()
    {
        return "[E] 구스 건드리기";
    }

    public void Interact(GameObject player)
    {
        if (currentState != GooseState.Wandering) return; // 이미 흥분 상태면 무시

        playerTarget = player;
        stateTimer = 4f; // 4초 동안 상태 유지

        if (Random.value > 0.5f)
        {
            // 50% 확률로 공격!
            currentState = GooseState.Attacking;
            if (sr != null) sr.color = Color.red; // 시각적 피드백 (빨간색 = 공격)
        }
        else
        {
            // 50% 확률로 도망!
            currentState = GooseState.Fleeing;
            if (sr != null) sr.color = Color.cyan; // 시각적 피드백 (청록색 = 도망)
        }
    }
}
