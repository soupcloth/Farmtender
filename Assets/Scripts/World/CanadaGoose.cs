using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 캐나다 거위. 대장 한 마리와 따라다니는 새끼들이 한 무리를 이룬다.
/// 도로 지도(RoadGraph)로 "여기가 도로인지"를 알고, 달려오는 차의 위치와 속도를 보고 미리 비킨다.
///  - 평소: 풀밭에서 풀을 쪼고, 도로를 건너지 않는 곳으로만 돌아다닌다. 도로 위에 있게 되면 가장 가까운 풀밭으로 나간다.
///  - 도로 건너기: 가끔 맞은편 풀밭으로 건너가고 싶어 하며, 양쪽에 차가 없을 때만 한 번에 건넌다.
///  - 차가 다가오거나 경적이 울리면: 가장 가까운 안전한 풀밭으로 도망가고, 근처의 무리도 함께 놀란다.
///  - 새끼들: 대장 뒤쪽에 자기 자리를 맡아 따라가며 서로 간격을 둔다.
/// </summary>
public class CanadaGoose : MonoBehaviour, IHonkListener, IInteractable
{
    public enum GooseState
    {
        Graze,    // 서서 쉬거나 풀을 쫀다 (대장과 혼자 사는 거위)
        Wander,   // 풀밭의 다른 자리로 걸어간다
        Follow,   // 대장 뒤쪽 자기 자리를 따라간다 (새끼들)
        Cross,    // 도로를 건넌다
        Flee,     // 차나 경적 때문에 놀라 안전한 곳으로 달아난다
        Retreat,  // 도로 위에 있다는 걸 알고 천천히 풀밭으로 나간다
        Attack,   // 플레이어를 쫓아가 쪼려 한다
    }

    private enum IdleLook { Idle, Pecking, Sitting }

    [Header("Flock")]
    [Tooltip("이 거위가 따라다니는 대장 (비워 두면 대장이거나 혼자 사는 거위)")]
    public CanadaGoose leader;
    [Tooltip("놀란 거위의 소리가 닿는 거리. 이 안의 거위도 함께 놀란다")]
    [SerializeField] private float alarmRadius = 9f;

    [Header("Movement")]
    public float walkSpeed = 2f;
    public float runSpeed = 6f;
    [Tooltip("도로를 건널 때의 속도")]
    public float crossSpeed = 4f;
    [Tooltip("속도가 바뀌는 빠르기")]
    [SerializeField] private float acceleration = 30f;

    [Header("Territory")]
    [Tooltip("한 번에 걸어가는 거리의 범위")]
    public float wanderRadius = 4f;
    [Tooltip("지금 있는 풀밭을 중심으로 이 거리 안에서만 돌아다닌다")]
    [SerializeField] private float territoryRadius = 14f;
    [Tooltip("처음 있던 자리에서 이 거리 이상 멀리 건너가지 않는다")]
    [SerializeField] private float maxRangeFromOrigin = 20f;
    [Tooltip("도로를 건너고 싶어지는 간격(초). 이 범위에서 무작위")]
    [SerializeField] private Vector2 crossInterval = new Vector2(25f, 50f);

    [Header("Road Sense")]
    [Tooltip("도로 가장자리에서 이만큼 떨어져 있어야 안전한 자리로 본다")]
    [SerializeField] private float roadMargin = 1.2f;
    [Tooltip("달려오는 차가 이 시간(초) 안에 닿을 자리는 위험하다고 본다")]
    [SerializeField] private float carLookSeconds = 3f;

    private GooseState state = GooseState.Graze;
    public GooseState State => state;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private CircleCollider2D body;
    private Color originalColor;
    private Vector3 originalScale;
    private float bodyRadius = 0.3f;

    private Vector2 home;        // 지금 지내는 풀밭의 중심
    private Vector2 origin;      // 처음 있던 자리
    private Vector2 heading = Vector2.down;
    private Vector2 moveTarget;  // 걸어가는 목적지 (Wander, Cross, Flee, Retreat)
    private Vector2 fleeAway;    // 도망치는 동안 "위험이 있는 쪽의 반대"

    private float stateTimer;
    private float senseTimer;
    private float nextCrossTime;
    private int crossRetries;
    private float blockedTime;   // 가려는데 못 가고 서 있은 시간
    private int steerSide = 1;   // 장애물을 만났을 때 피해 가는 쪽 (바뀌면 떨리므로 한 번 정하면 유지)
    private int panicSide;       // 차 정중앙에 있을 때 어느 쪽으로 비킬지
    private IdleLook idleLook = IdleLook.Idle;

    private bool alarmPending;
    private float alarmDelay;
    private Vector2 alarmAway;

    private GameObject attackTarget;

    private readonly List<CanadaGoose> followers = new List<CanadaGoose>();
    private static readonly List<CanadaGoose> all = new List<CanadaGoose>();
    private static readonly RaycastHit2D[] castHits = new RaycastHit2D[12];
    private static readonly Collider2D[] overlapHits = new Collider2D[12];

    private void OnEnable() { all.Add(this); }

    private void OnDisable() { all.Remove(this); }

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        body = GetComponent<CircleCollider2D>();
        if (sr != null) originalColor = sr.color;
        originalScale = transform.localScale;
        if (body != null)
        {
            Vector3 scale = transform.lossyScale;
            bodyRadius = Mathf.Max(0.15f, body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        }

        home = origin = transform.position;
        panicSide = Random.value < 0.5f ? 1 : -1;
        nextCrossTime = Time.time + Random.Range(crossInterval.x, crossInterval.y);

        if (leader != null) leader.followers.Add(this);
        EnterIdle(Random.Range(0.5f, 2f));
    }

    private void OnDestroy()
    {
        if (leader != null) leader.followers.Remove(this);
    }

    private Vector2 Pos => transform.position;

    // ═══════════════════════════════════════════════════════════
    //  상태 전환
    // ═══════════════════════════════════════════════════════════

    private void SetState(GooseState next)
    {
        state = next;
        blockedTime = 0f;
        if (sr != null) sr.color = originalColor;
        transform.localScale = originalScale;
    }

    // 하던 일을 마치고 쉬는 상태로: 새끼는 대장을 따라가고, 대장과 혼자 사는 거위는 풀밭에서 쉰다
    private void EnterIdle(float restSeconds)
    {
        SetState(leader != null ? GooseState.Follow : GooseState.Graze);
        stateTimer = restSeconds;
        idleLook = (IdleLook)Random.Range(0, 3);
    }

    private void StartWander()
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            Vector2 candidate = home + Random.insideUnitCircle * wanderRadius;
            if (Vector2.Distance(candidate, home) > territoryRadius) continue;
            if (NearRoad(candidate, roadMargin) || !IsFreeSpot(candidate)) continue;
            if (SegmentCrossesRoad(Pos, candidate)) continue; // 도로를 건너야 하는 자리는 건너기로 마음먹었을 때만 간다

            moveTarget = candidate;
            SetState(GooseState.Wander);
            stateTimer = 8f;
            return;
        }
        EnterIdle(Random.Range(2f, 4f)); // 갈 만한 자리가 없다: 조금 더 쉰다
    }

    private void StartFlee(Vector2 awayFromDanger, bool alarmOthers)
    {
        if (awayFromDanger.sqrMagnitude < 0.0001f) awayFromDanger = Random.insideUnitCircle.normalized;
        fleeAway = awayFromDanger.normalized;

        Vector2 spot;
        moveTarget = FindSafeSpot(fleeAway, out spot) ? spot : Pos + fleeAway * 5f;

        SetState(GooseState.Flee);
        stateTimer = 5f;
        if (sr != null) sr.color = Color.cyan;

        if (!alarmOthers) return;
        foreach (CanadaGoose other in all)
        {
            if (other == this || other.state == GooseState.Flee || other.state == GooseState.Attack) continue;
            if (Vector2.Distance(other.Pos, Pos) > alarmRadius) continue;
            other.alarmPending = true;
            other.alarmDelay = Random.Range(0.05f, 0.35f); // 한 마리씩 차례로 놀라 보이게
            other.alarmAway = fleeAway;
        }
    }

    private void StartRetreat()
    {
        Vector2 spot;
        moveTarget = FindSafeSpot(Vector2.zero, out spot) ? spot : Pos + Random.insideUnitCircle.normalized * 4f;
        SetState(GooseState.Retreat);
        stateTimer = 6f;
    }

    private void StartCross(Vector2 target)
    {
        moveTarget = target;
        SetState(GooseState.Cross);
        stateTimer = 12f;
        crossRetries = 0;
    }

    // ═══════════════════════════════════════════════════════════
    //  판단 (0.1초마다)
    // ═══════════════════════════════════════════════════════════

    private RoadGraph Graph => RoadGraph.Instance;

    private void Sense()
    {
        Vector2 away;
        if (ScanCars(out away))
        {
            if (state != GooseState.Flee) StartFlee(away, true);
            return;
        }

        // 도로 위에서 쉬고 있게 되었다 (놀라서 도망치다 멈췄거나, 건너다 멈춘 경우): 풀밭으로 나간다
        RoadGraph graph = Graph;
        if ((state == GooseState.Graze || state == GooseState.Wander) && graph != null && graph.IsOnRoad(Pos))
            StartRetreat();
    }

    /// <summary>
    /// 다가오는 차가 있는지 본다. 차가 가는 길(앞쪽 몇 초 거리, 옆으로 차 폭 안)에 내가 있으면 위험하다.
    /// away = 차의 옆쪽 방향 (비켜야 하는 쪽).
    /// </summary>
    private bool ScanCars(out Vector2 away)
    {
        away = Vector2.zero;
        RoadGraph graph = Graph;
        if (graph == null) return false;

        foreach (RoadDriver driver in graph.Traffic.Drivers)
        {
            if (driver.Finished || driver.Parked) continue;

            Vector2 forward = driver.Forward;
            float speed = Mathf.Abs(driver.Speed);
            if (driver.Speed < 0f) forward = -forward; // 뒤로 가는 차는 뒤쪽이 진행 방향이다

            Vector2 rel = Pos - driver.Position;
            float ahead = Vector2.Dot(rel, forward);
            float side = forward.x * rel.y - forward.y * rel.x; // 왼쪽이 +
            if (ahead < -1.2f || ahead > speed * carLookSeconds + 2.5f) continue;
            if (Mathf.Abs(side) > 1.55f) continue;
            if (speed < 0.3f && ahead > 3f) continue; // 서 있는 차는 바로 앞일 때만 (곧 출발할 수 있다)

            Vector2 left = new Vector2(-forward.y, forward.x);
            float sign = Mathf.Abs(side) > 0.2f ? Mathf.Sign(side) : panicSide;
            away = left * sign;
            return true;
        }
        return false;
    }

    // ═══════════════════════════════════════════════════════════
    //  도로와 안전한 자리
    // ═══════════════════════════════════════════════════════════

    // 이 자리가 도로 가장자리에서 margin 안쪽(도로 위 포함)인지
    private bool NearRoad(Vector2 point, float margin)
    {
        RoadGraph graph = Graph;
        if (graph == null) return false;

        int lane;
        float distance, lateral;
        return graph.TryFindNearestLane(point, Vector2.zero, graph.laneHalfWidth + margin, out lane, out distance, out lateral);
    }

    private bool SegmentCrossesRoad(Vector2 from, Vector2 to)
    {
        RoadGraph graph = Graph;
        if (graph == null) return false;

        float length = Vector2.Distance(from, to);
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / 0.6f));
        for (int i = 0; i <= steps; i++)
            if (graph.IsOnRoad(Vector2.Lerp(from, to, i / (float)steps))) return true;
        return false;
    }

    /// <summary>
    /// from에서 to로 가는 동안 도로를 지나는 자리마다, 그 자리로 오는 차가 없는지 본다.
    /// 서 있는 차도(정지선에서 곧 출발할 수 있으므로) 가까우면 오는 차로 친다.
    /// </summary>
    private bool IsCrossingClear(Vector2 from, Vector2 to)
    {
        RoadGraph graph = Graph;
        if (graph == null) return true;

        float length = Vector2.Distance(from, to);
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / 1f));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
            if (!graph.IsOnRoad(point)) continue;

            foreach (RoadDriver driver in graph.Traffic.Drivers)
            {
                if (driver.Finished || driver.Parked) continue;

                Vector2 forward = driver.Speed < 0f ? -driver.Forward : driver.Forward;
                Vector2 rel = point - driver.Position;
                float ahead = Vector2.Dot(rel, forward);
                float lateral = Mathf.Abs(forward.x * rel.y - forward.y * rel.x);
                float reach = Mathf.Max(12f, Mathf.Abs(driver.Speed) * 4f);
                if (ahead > -3f && ahead < reach && lateral < 2.6f) return false;
            }
        }
        return true;
    }

    private bool IsFreeSpot(Vector2 point)
    {
        int count = Physics2D.OverlapCircle(point, bodyRadius + 0.2f, ContactFilter2D.noFilter, overlapHits);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = overlapHits[i];
            if (hit == null || hit.isTrigger || hit == body) continue;
            if (hit.GetComponent<CanadaGoose>() != null) continue;
            return false;
        }
        return true;
    }

    // dir 방향으로 distance만큼 가는 길에 막는 것이 있는지 (다른 거위와 트리거는 막는 것으로 치지 않는다)
    private bool IsPathBlocked(Vector2 dir, float distance)
    {
        return IsLineBlocked(Pos, Pos + dir * distance);
    }

    private bool IsLineBlocked(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 0.01f) return false;

        int count = Physics2D.CircleCast(from, bodyRadius, delta / distance, ContactFilter2D.noFilter, castHits, distance);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = castHits[i].collider;
            if (hit == null || hit.isTrigger || hit == body) continue;
            if (hit.GetComponent<CanadaGoose>() != null) continue;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 가까운 안전한 풀밭을 찾는다: 도로 가장자리에서 떨어져 있고, 걸리는 것이 없고, 가는 길이 비어 있는 자리 중에서
    /// 가깝고 위험(awayFromDanger의 반대쪽)에서 먼 곳. awayFromDanger가 0이면 가장 가까운 곳.
    /// </summary>
    private bool FindSafeSpot(Vector2 awayFromDanger, out Vector2 spot)
    {
        spot = Pos;
        float best = float.MaxValue;
        bool found = false;

        for (int ring = 0; ring < 3; ring++)
        {
            float radius = 2.5f + ring * 2.5f;
            for (int k = 0; k < 16; k++)
            {
                float angle = k * 22.5f * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = Pos + dir * radius;

                if (NearRoad(point, roadMargin) || !IsFreeSpot(point) || IsPathBlocked(dir, radius)) continue;

                float cost = radius - 2.5f * Vector2.Dot(dir, awayFromDanger);
                if (cost < best)
                {
                    best = cost;
                    spot = point;
                    found = true;
                }
            }
            if (found) return true; // 가까운 고리에서 찾았으면 더 먼 곳은 보지 않는다
        }
        return false;
    }

    // ═══════════════════════════════════════════════════════════
    //  움직임
    // ═══════════════════════════════════════════════════════════

    // 가려는 방향에 장애물이 있으면 비어 있는 방향으로 돌려 준다 (한 번 정한 쪽을 유지해서 떨지 않게)
    private Vector2 Steer(Vector2 dir, float look)
    {
        if (!IsPathBlocked(dir, look)) return dir;

        float[] angles = { 30f, 60f, 90f, 130f };
        foreach (float angle in angles)
        {
            for (int tries = 0; tries < 2; tries++)
            {
                int side = tries == 0 ? steerSide : -steerSide;
                Vector2 turned = Rotate(dir, angle * side);
                if (IsPathBlocked(turned, look)) continue;
                steerSide = side;
                return turned;
            }
        }
        return Vector2.zero;
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    // 다른 거위와 너무 가까우면 서로 밀어내서 한 점에 뭉치지 않게 한다
    private Vector2 Separate(Vector2 dir)
    {
        Vector2 push = Vector2.zero;
        foreach (CanadaGoose other in all)
        {
            if (other == this) continue;
            Vector2 offset = Pos - other.Pos;
            float distance = offset.magnitude;
            if (distance < 0.9f && distance > 0.001f) push += offset / distance * ((0.9f - distance) / 0.9f);
        }
        if (push == Vector2.zero) return dir;

        Vector2 mixed = dir + push * 1.2f;
        return mixed.sqrMagnitude > 0.0001f ? mixed.normalized : dir;
    }

    /// <summary>목적지로 걸어간다. 도착했으면 true.</summary>
    private bool MoveToward(Vector2 target, float speed)
    {
        Vector2 to = target - Pos;
        float distance = to.magnitude;
        if (distance < 0.25f)
        {
            Stop();
            return true;
        }

        Vector2 dir = Separate(Steer(to / distance, Mathf.Min(1.2f, distance + bodyRadius)));
        Vector2 velocity = dir * speed;
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, velocity, acceleration * Time.fixedDeltaTime);

        if (rb.linearVelocity.sqrMagnitude > 0.04f) heading = Vector2.Lerp(heading, rb.linearVelocity.normalized, 0.2f).normalized;

        // 가려는데 못 가고 서 있으면 알 수 있게 센다
        blockedTime = rb.linearVelocity.magnitude < speed * 0.15f ? blockedTime + Time.fixedDeltaTime : 0f;
        return false;
    }

    private void Stop()
    {
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, Vector2.zero, acceleration * Time.fixedDeltaTime);
        blockedTime = 0f;
    }

    private bool IsStuck => blockedTime > 1.5f;

    // ═══════════════════════════════════════════════════════════
    //  상태별 동작
    // ═══════════════════════════════════════════════════════════

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        if (alarmPending)
        {
            alarmDelay -= dt;
            if (alarmDelay <= 0f)
            {
                alarmPending = false;
                // 도로 근처에 있을 때만 같이 도망간다 (멀리 있는 거위는 쳐다보기만 한다)
                if (state != GooseState.Flee && state != GooseState.Attack && (NearRoad(Pos, 2.5f) || state == GooseState.Cross))
                    StartFlee(alarmAway, false);
            }
        }

        senseTimer -= dt;
        if (senseTimer <= 0f)
        {
            senseTimer = 0.1f;
            Sense();
        }

        stateTimer -= dt;
        switch (state)
        {
            case GooseState.Graze: UpdateGraze(); break;
            case GooseState.Wander: UpdateWander(); break;
            case GooseState.Follow: UpdateFollow(); break;
            case GooseState.Cross: UpdateCross(); break;
            case GooseState.Flee: UpdateFlee(); break;
            case GooseState.Retreat: UpdateRetreat(); break;
            case GooseState.Attack: UpdateAttack(); break;
        }
    }

    private void Peck(bool active)
    {
        bool bob = active && Mathf.PingPong(Time.time * 5f, 1f) > 0.5f;
        transform.localScale = bob ? new Vector3(originalScale.x, originalScale.y * 0.8f, originalScale.z) : originalScale;
    }

    private void UpdateGraze()
    {
        Stop();
        Peck(idleLook == IdleLook.Pecking);
        if (stateTimer > 0f) return;

        // 도로를 건너고 싶어질 때가 되었으면 건널 자리를 찾아본다
        if (Time.time >= nextCrossTime && TryPlanCross()) return;
        StartWander();
    }

    // 맞은편 풀밭 자리를 찾는다. 찾았고 지금 차가 없으면 건너기 시작하고, 차가 있으면 잠시 뒤 다시 본다
    private bool TryPlanCross()
    {
        if (Graph == null)
        {
            nextCrossTime = Time.time + 30f;
            return false;
        }

        for (int attempt = 0; attempt < 14; attempt++)
        {
            Vector2 candidate = Pos + Random.insideUnitCircle.normalized * Random.Range(7f, 13f);
            if (Vector2.Distance(candidate, origin) > maxRangeFromOrigin) continue;
            if (NearRoad(candidate, roadMargin) || !IsFreeSpot(candidate)) continue;
            if (!SegmentCrossesRoad(Pos, candidate)) continue; // 건너는 길이어야 한다
            if (IsLineBlocked(Pos, candidate)) continue;       // 건물 같은 것에 막히면 안 된다

            if (IsCrossingClear(Pos, candidate))
            {
                StartCross(candidate);
                nextCrossTime = Time.time + Random.Range(crossInterval.x, crossInterval.y);
                return true;
            }

            // 차가 있다: 길가에서 잠시 기다렸다가 다시 살핀다 (너무 오래 기다리면 단념한다)
            crossRetries++;
            if (crossRetries >= 6)
            {
                crossRetries = 0;
                nextCrossTime = Time.time + Random.Range(crossInterval.x, crossInterval.y);
            }
            else
            {
                nextCrossTime = Time.time + 1.5f;
            }
            return false;
        }

        nextCrossTime = Time.time + 15f;
        return false;
    }

    private void UpdateWander()
    {
        if (MoveToward(moveTarget, walkSpeed) || stateTimer <= 0f || IsStuck)
            EnterIdle(Random.Range(2f, 5f));
    }

    private void UpdateFollow()
    {
        if (leader == null)
        {
            EnterIdle(1f);
            return;
        }

        Vector2 slot = SlotPosition();
        float distance = Vector2.Distance(Pos, slot);

        // 대장이 도로 맞은편에 있으면 차가 없을 때만 건너 따라간다 (대장이 건너는 중이면 같이 건넌다)
        if (distance > 0.5f && leader.state != GooseState.Cross && SegmentCrossesRoad(Pos, slot) && !IsCrossingClear(Pos, slot))
        {
            Stop();
            return;
        }

        if (distance < 0.6f)
        {
            Stop();
            if (stateTimer <= 0f)
            {
                idleLook = Random.value < 0.4f ? IdleLook.Pecking : IdleLook.Idle;
                stateTimer = Random.Range(1.5f, 4f);
            }
            Peck(idleLook == IdleLook.Pecking);
            return;
        }

        transform.localScale = originalScale;
        float speed = distance > 6f ? runSpeed : (distance > 2.5f ? walkSpeed * 1.8f : walkSpeed);
        MoveToward(slot, speed);
    }

    // 대장 뒤쪽 자리: 번호 순서대로 좌우로 번갈아 한 줄씩 뒤에 선다
    private Vector2 SlotPosition()
    {
        int index = Mathf.Max(0, leader.followers.IndexOf(this));
        Vector2 back = -leader.heading;
        Vector2 side = new Vector2(-back.y, back.x);
        float row = 1.3f + (index / 2) * 1.1f;
        float lateral = (index % 2 == 0 ? 1f : -1f) * 0.8f;
        return leader.Pos + back * row + side * lateral;
    }

    private void UpdateCross()
    {
        if (MoveToward(moveTarget, crossSpeed))
        {
            home = Pos; // 건너온 쪽 풀밭이 이제 지내는 곳이다
            EnterIdle(Random.Range(2f, 4f));
        }
        else if (stateTimer <= 0f || IsStuck)
        {
            EnterIdle(1f);
        }
    }

    private void UpdateFlee()
    {
        bool arrived = MoveToward(moveTarget, runSpeed);
        if (IsStuck && stateTimer > 0.5f)
        {
            // 길이 막혀 못 가고 있다: 다른 방향의 안전한 자리를 다시 찾는다
            Vector2 spot;
            Vector2 retry = Rotate(fleeAway, Random.Range(-90f, 90f));
            moveTarget = FindSafeSpot(retry, out spot) ? spot : Pos + retry * 4f;
            blockedTime = 0f;
        }
        if (arrived || stateTimer <= 0f) EnterIdle(Random.Range(1.5f, 3f)); // 놀란 가슴을 진정시킨다
    }

    private void UpdateRetreat()
    {
        if (MoveToward(moveTarget, walkSpeed * 1.8f) || stateTimer <= 0f || IsStuck) EnterIdle(Random.Range(1f, 2f));
    }

    private void UpdateAttack()
    {
        if (attackTarget == null || stateTimer <= 0f)
        {
            EnterIdle(Random.Range(1f, 2f));
            return;
        }

        Vector2 target = attackTarget.transform.position;
        if (Vector2.Distance(Pos, target) > 1.1f)
        {
            transform.localScale = originalScale;
            MoveToward(target, runSpeed * 0.8f);
        }
        else
        {
            Stop();
            Peck(true); // 쪼는 시늉
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  플레이어와 경적
    // ═══════════════════════════════════════════════════════════

    public string GetPromptText()
    {
        string text = (LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English) ? "Interact Goose" : "구스 건드리기";
        return $"[E] {text}";
    }

    public void Interact(GameObject player)
    {
        if (Random.value > 0.5f)
        {
            attackTarget = player;
            SetState(GooseState.Attack);
            stateTimer = 4f;
            if (sr != null) sr.color = Color.red;
        }
        else
        {
            StartFlee((Vector2)transform.position - (Vector2)player.transform.position, false);
        }
    }

    public void OnHeardHonk(Vector2 honkerPosition)
    {
        // 경적을 울린 차 쪽의 반대로 도망간다. 차가 가는 길 위에 있었다면 Sense가 옆으로 비키는 방향을 다시 정한다
        StartFlee((Vector2)transform.position - honkerPosition, true);
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;

        Gizmos.color = state == GooseState.Flee ? Color.cyan : (state == GooseState.Cross ? Color.yellow : Color.green);
        if (state == GooseState.Wander || state == GooseState.Cross || state == GooseState.Flee || state == GooseState.Retreat)
            Gizmos.DrawLine(transform.position, moveTarget);
        Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
        Gizmos.DrawWireSphere(home, territoryRadius);
    }
}
