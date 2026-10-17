using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 걸어 다니는 행인 (임시 네모 모습). 보행 지도(WalkGraph)의 맵 끝에서 나타나 목적지 맵 끝까지 도보를 따라 걷고 사라진다.
/// 도보에서는 진행 방향 오른쪽으로 비켜 걷는다. 횡단보도는 언제나 사람이 우선이다: 다가가면 교통 관리에 건너겠다고 알리고
/// (차는 그 앞에서 선다), 차가 몸으로 횡단보도를 막고 있거나 너무 가까워 설 수 없을 때만 도보 위 대기 자리에서 기다린다.
/// 다른 사람(행인, 플레이어, 거위, 차 손님)과 겹치지 않게 비켜 걷고, 서 있는 사람 뒤에서는 줄을 서거나 옆에 선다.
/// 손님이 된 행인은 펍 정문으로 들어가 실내 의자에 앉았다가 나와서 다시 맵 끝으로 간다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Pedestrian : MonoBehaviour
{
    private enum Step { Walking, PubToPlace, PubStaying, PubToDoor }

    private static readonly List<Pedestrian> all = new List<Pedestrian>();
    public static int Count => all.Count;

    private WalkGraph graph;
    private Rigidbody2D rb;
    private float speed;
    private float sideOffset;         // 진행 방향 오른쪽으로 비켜 걷는 거리
    private bool visitPub;            // 손님인지 (펍 정문이 첫 목적지)
    private int finalExit;            // 마지막에 사라질 맵 끝

    private Step step;
    private readonly List<Vector2> points = new List<Vector2>();   // 걸어갈 점들
    private readonly List<WalkEdge> pointEdges = new List<WalkEdge>(); // 그 점으로 가는 길이 속한 선 (횡단보도인지 보려고)
    private int pointIndex;
    private bool crossingCommitted;   // 횡단보도를 건너기 시작했는지
    private int claimedCrosswalk = -1; // 건너겠다고 알린 횡단보도 (교통 관리 번호)
    private int claimedPoint = -1;     // 그 횡단보도 끝 점의 번호 (지나면 알림을 거둔다)
    private const float ClaimDistance = 2.5f; // 횡단보도 시작까지 이만큼 남으면 건너겠다고 알린다 (차가 미리 줄인다)
    private const float WaitBack = 0.5f;      // 기다릴 때는 횡단보도 시작(도로 가장자리)에서 이만큼 도보 쪽에 선다

    private enum Wait { None, Car, Queue }
    private Wait waiting;             // 왜 서 있는지 (기즈모로 보여 준다)
    private float tieBreak;           // 같은 자리에 겹친 사람끼리 어느 쪽으로 비킬지 (+1 / -1)
    private static readonly List<Collider2D> nearby = new List<Collider2D>();
    private const float MinSeparation = 0.6f; // 행인끼리 이보다 가까우면 서로 밀어낸다 (앞뒤 가리지 않고)
    private Collider2D bodyCollider;
    private PersonLook look; // 사람 그림 (없으면 임시 네모)

    // 다른 행인 피하기
    private const float AvoidRange = 1.6f;     // 이 거리 안의 사람만 본다
    private const float PersonalSpace = 0.75f; // 옆으로 이만큼 떨어져 있으면 그냥 지나친다
    private const float MaxDodge = 0.6f;       // 도보에서 옆으로 비켜서는 최대 거리 (횡단보도에서는 절반)
    private const float DodgeRate = 1.6f;      // 옆으로 비켜서는 빠르기 (칸/초)
    private float dodge;                        // 지금 비켜 선 거리 (+면 진행 방향 오른쪽)
    private Vector2 heading = Vector2.right;    // 지금 걷는 방향 (다른 행인이 마주 오는지 보려고)
    private float currentSpeed;                 // 지금 걷는 속도

    // 펍 안
    private List<Vector2> pubPath;
    private int pubIndex;
    private int place = -1;
    private bool seated;
    private float stayTimer;
    private int doorNode = -1;

    private static readonly Color[] Colors =
    {
        new Color(0.55f, 0.55f, 0.6f), new Color(0.35f, 0.45f, 0.6f), new Color(0.6f, 0.45f, 0.35f),
        new Color(0.45f, 0.6f, 0.5f), new Color(0.7f, 0.65f, 0.5f), new Color(0.5f, 0.4f, 0.6f),
    };

    public void Init(WalkGraph walkGraph, List<int> route, int exitNode, bool toPub, Sprite bodySprite, float walkSpeed, PersonArt art = null)
    {
        graph = walkGraph;
        speed = walkSpeed;
        visitPub = toPub;
        finalExit = exitNode;
        sideOffset = Random.Range(0.25f, 0.9f);
        tieBreak = Random.value < 0.5f ? -1f : 1f;
        all.Add(this);

        look = PersonLook.Create(transform, art, 5);
        if (look == null)
        {
            // 사람 그림이 없으면 예전 임시 네모
            GameObject body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            body.transform.localScale = new Vector3(0.7f, 1.4f, 1f);
            SpriteRenderer sr = body.AddComponent<SpriteRenderer>();
            sr.sprite = bodySprite;
            sr.color = Colors[Random.Range(0, Colors.Length)];
            sr.sortingOrder = 5;
            gameObject.AddComponent<HeadlightReceiver>().Init(sr); // 차 전조등 빛 안에 들어가면 몸이 밝아진다
        }
        else
        {
            gameObject.AddComponent<HeadlightReceiver>().Init(look.ShapeRenderer); // 빛은 몸 전체 실루엣 모양으로 받는다
        }

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.5f, 0.4f);
        col.offset = new Vector2(0f, 0.2f);
        bodyCollider = col;

        SetRoute(route);
        Vector2 start = points.Count > 0 ? points[0] : graph.nodes[route[0]].position;
        transform.position = start;
        rb.position = start;
    }

    private void OnDestroy()
    {
        all.Remove(this);
        ReleaseCrosswalk();
        PubCustomerManager pub = PubCustomerManager.Instance;
        if (pub != null && place >= 0 && (step == Step.PubToPlace || step == Step.PubStaying)) pub.ReleasePlace(place, seated);
    }

    // 지도 위의 길(점 번호들)을 걸어갈 점들로 바꾼다. 선마다 진행 방향 오른쪽으로 sideOffset만큼 비켜 걷는다
    private void SetRoute(List<int> route)
    {
        points.Clear();
        pointEdges.Clear();
        pointIndex = 0;
        ReleaseCrosswalk();
        for (int i = 1; i < route.Count; i++)
        {
            Vector2 a = graph.nodes[route[i - 1]].position, b = graph.nodes[route[i]].position;
            WalkEdge edge = graph.EdgeBetween(route[i - 1], route[i]);
            Vector2 dir = (b - a).normalized;
            float offset = edge != null && edge.kind == WalkEdgeKind.DoorPath ? 0f : sideOffset;
            Vector2 right = new Vector2(dir.y, -dir.x) * offset;

            points.Add(a + right);
            pointEdges.Add(null); // 선의 시작점으로 옮겨 가는 짧은 걸음 (모퉁이)
            points.Add(b + right);
            pointEdges.Add(edge);
        }
    }

    private void Update()
    {
        // 걷는 방향과 빠르기에 맞는 그림 (펍 안에 머무는 동안은 정면을 보고 서 있다)
        if (look == null) return;
        if (step == Step.PubStaying) look.Face(0);
        else look.SetMotion(heading, currentSpeed, Time.deltaTime);
    }

    private void FixedUpdate()
    {
        if (graph == null) return;
        float dt = Time.fixedDeltaTime;

        switch (step)
        {
            case Step.Walking: WalkRoute(dt); break;
            case Step.PubToPlace: if (WalkPath(pubPath, ref pubIndex, dt)) { stayTimer = PubCustomerManager.Instance != null ? PubCustomerManager.Instance.RandomStay() : 20f; step = Step.PubStaying; } break;
            case Step.PubStaying: StayInPub(dt); break;
            case Step.PubToDoor: if (WalkPath(pubPath, ref pubIndex, dt)) LeavePub(); break;
        }
    }

    private void WalkRoute(float dt)
    {
        if (pointIndex >= points.Count) { Arrive(); return; }

        RoadTraffic traffic = RoadGraph.Instance != null ? RoadGraph.Instance.Traffic : null;
        graph.RegisterCrosswalks(traffic);

        // 다 건넌 횡단보도의 알림을 거둔다
        if (claimedPoint >= 0 && pointIndex > claimedPoint) ReleaseCrosswalk();

        waiting = Wait.None;
        float maxTravel = float.PositiveInfinity;
        int cross = UpcomingCrosswalk();
        if (cross >= 0)
        {
            WalkEdge edge = pointEdges[cross];
            if (cross == pointIndex)
            {
                // 이미 횡단보도 위: 멈추지 않고 건넌다
                Claim(traffic, edge, cross);
                Commit(traffic);
            }
            else if (!(crossingCommitted && claimedPoint == cross))
            {
                float toCurb = PathDistance(rb.position, pointIndex, cross - 1);
                if (toCurb < ClaimDistance)
                {
                    // 건너겠다고 알린다 (차는 횡단보도 앞에서 선다). 건너도 되면 그대로 걸어 들어가고,
                    // 차가 몸으로 막고 있거나 너무 가까워 설 수 없으면 도보 위 대기 자리에서 기다린다
                    Claim(traffic, edge, cross);
                    bool go = traffic == null || traffic.CanStartCrossing(edge.crosswalk);
                    if (go && toCurb < WaitBack + 0.05f) Commit(traffic);
                    else if (!go)
                    {
                        maxTravel = Mathf.Max(0f, toCurb - WaitBack);
                        if (maxTravel < 0.05f) waiting = Wait.Car;
                    }
                }
            }
        }

        if (WalkPath(points, ref pointIndex, dt, true, maxTravel)) Arrive();
    }

    // 지금 걷는 점부터 몇 점 안에 있는 횡단보도 선의 끝 점 번호 (없으면 -1). 그 앞 점이 횡단보도 시작(도로 가장자리)이다
    private int UpcomingCrosswalk()
    {
        for (int j = pointIndex; j < pointEdges.Count && j <= pointIndex + 2; j++)
            if (pointEdges[j] != null && pointEdges[j].kind == WalkEdgeKind.Crosswalk) return j;
        return -1;
    }

    // 지금 자리에서 점들을 따라 target 점까지 걸어갈 거리
    private float PathDistance(Vector2 position, int from, int target)
    {
        if (target < from) return 0f;
        float distance = Vector2.Distance(position, points[from]);
        for (int k = from + 1; k <= target; k++) distance += Vector2.Distance(points[k - 1], points[k]);
        return distance;
    }

    private void Claim(RoadTraffic traffic, WalkEdge edge, int crossPoint)
    {
        if (claimedPoint == crossPoint) return;
        ReleaseCrosswalk();
        claimedPoint = crossPoint;
        claimedCrosswalk = edge.crosswalk;
        if (traffic != null && claimedCrosswalk >= 0) traffic.Claim(claimedCrosswalk);
    }

    private void Commit(RoadTraffic traffic)
    {
        if (crossingCommitted) return;
        crossingCommitted = true;
        if (traffic != null && claimedCrosswalk >= 0) traffic.Commit(claimedCrosswalk);
    }

    private void ReleaseCrosswalk()
    {
        if (claimedCrosswalk >= 0 && RoadGraph.Instance != null) RoadGraph.Instance.Traffic.Release(claimedCrosswalk, crossingCommitted);
        claimedCrosswalk = -1;
        claimedPoint = -1;
        crossingCommitted = false;
    }

    /// <summary>
    /// 앞에 있는 사람들(행인, 플레이어, 거위, 차 손님)을 보고, 옆으로 비켜설 쪽(+ 오른쪽, - 왼쪽)과 속도 배율을 정한다.
    /// 마주 오는 사람은 서로 자기 오른쪽으로 비켜 지나가고, 서 있는 사람은 그 사람이 없는 쪽으로 돌아가며,
    /// 바로 앞에 서 있으면 그 뒤에 줄을 선다 (횡단보도 위에서는 줄을 서지 않고 비켜 지나간다: 건너는 길을 막지 않게).
    /// 같은 쪽으로 가는 앞사람은 내가 더 빠르면 왼쪽으로 앞지르고 아니면 그 뒤에서 속도를 맞춘다.
    /// </summary>
    private void Avoid(Vector2 position, Vector2 dir, bool onCrosswalk, out float push, out float speedScale)
    {
        push = 0f;
        speedScale = 1f;
        Vector2 right = new Vector2(dir.y, -dir.x);
        foreach (Pedestrian other in all)
        {
            if (other == this || other.step != Step.Walking || other.rb == null) continue;
            AvoidOne(other.rb.position - position, other.heading, other.currentSpeed, dir, right, onCrosswalk, ref push, ref speedScale);
        }

        // 행인이 아닌 사람들 (플레이어, 거위, 차 손님): 물리 몸으로 찾는다
        nearby.Clear();
        Physics2D.OverlapCircle(position, AvoidRange, ContactFilter2D.noFilter, nearby);
        foreach (Collider2D col in nearby)
        {
            if (col == null || col.isTrigger) continue;
            if (col.GetComponentInParent<RoadCar>() != null)
            {
                // 차: 서 있는 물체처럼 그 차가 없는 쪽으로 비켜 간다 (멈춰 기다리지는 않는다: 차가 사람을 보고 서므로, 서로 기다리지 않게)
                Vector2 near = col.ClosestPoint(position) - position;
                float carAhead = Vector2.Dot(near, dir), carSide = Vector2.Dot(near, right);
                if (carAhead > -0.1f && carAhead < 1.2f && Mathf.Abs(carSide) < 0.6f)
                    push += Mathf.Abs(carSide) < 0.05f ? tieBreak * 2f : (carSide > 0f ? -2f : 2f);
                continue;
            }
            if (!(col.CompareTag("Player") || col.CompareTag("NPC"))) continue;
            if (col.attachedRigidbody == rb || col.GetComponentInParent<Pedestrian>() != null) continue;
            Rigidbody2D body = col.attachedRigidbody;
            Vector2 at = body != null ? body.position : (Vector2)col.bounds.center;
            Vector2 velocity = body != null && body.bodyType == RigidbodyType2D.Dynamic ? body.linearVelocity : Vector2.zero;
            float otherSpeed = velocity.magnitude;
            AvoidOne(at - position, otherSpeed > 0.05f ? velocity / otherSpeed : dir, otherSpeed, dir, right, onCrosswalk, ref push, ref speedScale);
        }
    }

    private void AvoidOne(Vector2 rel, Vector2 otherHeading, float otherSpeed, Vector2 dir, Vector2 right, bool onCrosswalk, ref float push, ref float speedScale)
    {
        if (rel.sqrMagnitude > AvoidRange * AvoidRange) return;
        float ahead = Vector2.Dot(rel, dir);
        if (ahead < -0.1f) return;                          // 내 뒤에 있다
        float side = Vector2.Dot(rel, right);
        if (Mathf.Abs(side) > PersonalSpace) return;        // 옆으로 충분히 떨어져 있다

        bool moving = otherSpeed > 0.05f;
        bool sameWay = moving && Vector2.Dot(otherHeading, dir) > 0.3f;
        if (moving && !sameWay)
        {
            push += 1f;                                     // 마주 오는 사람: 오른쪽으로 비켜 지나간다
        }
        else if (!moving)
        {
            // 서 있는 사람: 그 사람이 없는 쪽으로 돈다. 거의 같은 자리에 겹쳐 있으면 정해 둔 쪽으로 비킨다
            push += Mathf.Abs(side) < 0.05f ? tieBreak : (side > 0f ? -1f : 1f);
            // 바로 앞에 서 있으면 그 뒤에 선다 (나란히 겹쳐 선 사람끼리는 서로 기다리지 않고 옆으로만 비킨다)
            if (!onCrosswalk && ahead > 0.15f && Mathf.Abs(side) < 0.45f)
                speedScale = Mathf.Min(speedScale, Mathf.Clamp01((ahead - 0.6f) / 0.5f));
        }
        else if (speed > otherSpeed + 0.15f) push -= 1f;   // 느린 앞사람: 왼쪽으로 앞지른다
        else speedScale = Mathf.Min(speedScale, Mathf.Clamp01((ahead - 0.6f) / 0.6f)); // 뒤에서 따라간다
    }

    // path를 따라 한 걸음 걷는다 (maxTravel보다 멀리 가지 않는다). 끝에 닿으면 true.
    // onRoute이면 바깥 길(도보·횡단보도)을 걷는 중이다: 다른 사람을 피해 옆으로 비켜서고, 서 있는 사람 뒤에서는 줄을 선다
    private bool WalkPath(List<Vector2> path, ref int index, float dt, bool onRoute = false, float maxTravel = float.PositiveInfinity)
    {
        Vector2 position = rb.position;
        float budget = Mathf.Min(speed * dt, maxTravel);
        Vector2 right = Vector2.zero;
        if (onRoute && index < path.Count)
        {
            // 비켜서는 방향은 지금 걷는 구간(앞 점 → 목표 점)의 방향으로 정한다. 내 위치에서 목표를 보는 방향으로 정하면
            // 목표에 가까워질수록 그 방향이 돌아가 옆으로 옮긴 목표도 같이 돌고, 목표 주위를 계속 맴돌게 된다
            Vector2 segment = index > 0 ? path[index] - path[index - 1] : path[index] - position;
            Vector2 dir = segment.sqrMagnitude > 0.0001f ? segment.normalized : heading;
            bool crossing = index < pointEdges.Count && pointEdges[index] != null && pointEdges[index].kind == WalkEdgeKind.Crosswalk;
            float push, speedScale;
            Avoid(position, dir, crossing, out push, out speedScale);
            float limit = crossing ? MaxDodge * 0.5f : MaxDodge;
            dodge = Mathf.MoveTowards(dodge, Mathf.Clamp(push, -1f, 1f) * limit, DodgeRate * dt);
            budget *= speedScale;
            if (speedScale < 0.05f && waiting == Wait.None) waiting = Wait.Queue;
            right = new Vector2(dir.y, -dir.x);

            // 서 있는 동안에도 옆으로는 비켜선다 (기다리는 사람끼리 한 자리에 겹치지 않게)
            if (budget <= 0.0001f)
            {
                float lateral = Vector2.Dot(position - path[index], right);
                position += right * (Mathf.MoveTowards(lateral, dodge, DodgeRate * dt) - lateral);
            }
        }
        Vector2 start = position;
        while (index < path.Count && budget > 0f)
        {
            Vector2 target = path[index] + right * dodge; // 비켜 선 만큼 옆으로 옮긴 점을 향해 걷는다
            float distance = Vector2.Distance(position, target);
            if (distance > budget)
            {
                position = Vector2.MoveTowards(position, target, budget);
                budget = 0f;
                break;
            }
            position = target;
            budget -= distance;
            index++;
        }
        Vector2 moved = position - start; // 옆으로만 비켜선 것은 걸음으로 치지 않는다 (서 있는 사람으로 보이게)
        if (onRoute)
        {
            position = Separate(position, dt);                     // 다른 행인과 겹치지 않게 서로 밀어낸다
            position = KeepClearOfCars(bodyCollider, position);    // 차와 겹치면 차가 사람을 밀어낸다
        }
        rb.MovePosition(position);
        currentSpeed = moved.magnitude / Mathf.Max(dt, 0.0001f);
        if (moved.sqrMagnitude > 0.000001f) heading = moved.normalized;
        return index >= path.Count;
    }

    // 다른 행인이 MinSeparation보다 가까우면 그만큼 떨어지도록 밀어낸다. 양쪽이 같은 계산을 하므로 서로 절반씩 물러난다
    private Vector2 Separate(Vector2 position, float dt)
    {
        Vector2 offset = Vector2.zero;
        foreach (Pedestrian other in all)
        {
            if (other == this || other.step != Step.Walking || other.rb == null) continue;
            Vector2 d = position - other.rb.position;
            float dist = d.magnitude;
            if (dist >= MinSeparation) continue;
            Vector2 away = dist > 0.001f ? d / dist : new Vector2(-heading.y, heading.x) * tieBreak; // 완전히 겹치면 정해 둔 옆으로
            offset += away * (MinSeparation - dist) * 0.5f;
        }
        float max = 2f * dt; // 한 번에 너무 튀지 않게
        if (offset.sqrMagnitude > max * max) offset = offset.normalized * max;
        return position + offset;
    }

    private static readonly List<Collider2D> carHits = new List<Collider2D>();

    /// <summary>
    /// 사람 몸(me)이 차와 겹치면 차 밖으로 밀어낸 자리를 돌려준다 (사람은 차를 밀지 못하고, 차가 사람을 민다).
    /// 사람과 차의 물리 충돌은 끈다: 플레이어가 모는 차(물리로 움직임)가 사람을 벽처럼 여겨 막히지 않게.
    /// </summary>
    public static Vector2 KeepClearOfCars(Collider2D me, Vector2 position)
    {
        if (me == null) return position;
        carHits.Clear();
        Physics2D.OverlapCircle(position, 3f, ContactFilter2D.noFilter, carHits);
        foreach (Collider2D car in carHits)
        {
            if (car == null || car.isTrigger || car.GetComponentInParent<RoadCar>() == null) continue;
            Physics2D.IgnoreCollision(me, car, true);
            ColliderDistance2D cd = Physics2D.Distance(me, car);
            if (!cd.isValid || !cd.isOverlapped) continue;
            // 차 중심에서 멀어지는 쪽으로 겹친 만큼 (normal의 방향은 상황에 따라 다를 수 있어 차 중심을 보고 정한다)
            Vector2 dir = cd.normal;
            if (Vector2.Dot(dir, position - (Vector2)car.bounds.center) < 0f) dir = -dir;
            position += dir * (Mathf.Abs(cd.distance) + 0.02f);
        }
        return position;
    }

    private void OnDrawGizmos()
    {
        // 왜 서 있는지: 빨강 = 차가 횡단보도를 막고 있다, 노랑 = 앞사람 뒤에 줄을 섰다, 초록 = 횡단보도를 건너는 중
        Color color;
        if (waiting == Wait.Car) color = Color.red;
        else if (waiting == Wait.Queue) color = Color.yellow;
        else if (crossingCommitted) color = Color.green;
        else return;
        Gizmos.color = color;
        Gizmos.DrawSphere(transform.position + new Vector3(0f, 1.7f, 0f), 0.15f);
    }

    // 길 끝에 닿았다: 손님이면 펍 정문으로 들어가고, 아니면 맵 끝에서 사라진다
    private void Arrive()
    {
        PubCustomerManager pub = PubCustomerManager.Instance;
        if (!visitPub || pub == null)
        {
            Destroy(gameObject);
            return;
        }

        visitPub = false; // 한 번만 들른다
        doorNode = graph.NearestNode(rb.position);
        if (!pub.TakePlace(pub.FrontInsideDoor, out place, out seated, out pubPath))
        {
            // 펍이 꽉 찼다: 들어가지 않고 그냥 지나간다
            ContinueToExit();
            return;
        }
        MoveTo(pub.FrontInsideDoor);
        pubIndex = 0;
        step = Step.PubToPlace;
    }

    private void StayInPub(float dt)
    {
        stayTimer -= dt;
        if (stayTimer > 0f) return;

        PubCustomerManager pub = PubCustomerManager.Instance;
        if (pub != null) pub.ReleasePlace(place, seated);
        place = -1;
        // 왔던 길을 거꾸로 정문 안쪽까지
        pubPath.Reverse();
        pubPath.RemoveAt(0);
        if (pub != null) pubPath.Add(pub.FrontInsideDoor);
        pubIndex = 0;
        step = Step.PubToDoor;
    }

    // 정문으로 나와 맵 끝으로 간다
    private void LeavePub()
    {
        MoveTo(graph.nodes[doorNode].position);
        ContinueToExit();
    }

    private void ContinueToExit()
    {
        List<int> route = new List<int>();
        int from = doorNode >= 0 ? doorNode : graph.NearestNode(rb.position);
        if (!graph.FindRoute(from, finalExit, route) || route.Count < 2)
        {
            Destroy(gameObject);
            return;
        }
        SetRoute(route);
        step = Step.Walking;
    }

    // 문을 지날 때 순간이동한다 (보간 때문에 끌려가 보이지 않게 Transform과 Rigidbody를 함께 옮긴다)
    private void MoveTo(Vector2 point)
    {
        transform.position = point;
        rb.position = point;
    }
}
