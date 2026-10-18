using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 걸어 다니는 행인. 보행 지도(WalkGraph)의 맵 끝에서 나타나 목적지 맵 끝까지 도보를 따라 걷고 사라진다.
/// 바깥 걷기 계산(횡단보도는 언제나 사람 우선, 다른 사람과 차 피하기, 줄 서기, 제자리걸음 풀기)은 순수 계산인 WalkAgent가 맡고,
/// 여기서는 그 결과를 Rigidbody에 옮기고 행인이 아닌 사람(플레이어, 거위, 차 손님)을 물리로 찾아 넘겨준다.
/// 손님이 된 행인은 펍 정문으로 들어가 실내 의자에 앉았다가 나와서 다시 맵 끝으로 간다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Pedestrian : MonoBehaviour
{
    private enum Step { Walking, PubToPlace, PubStaying, PubToDoor }

    private static readonly List<Pedestrian> all = new List<Pedestrian>();
    private static readonly List<WalkAgent> crowd = new List<WalkAgent>(); // 바깥을 걷는 행인들 (서로 비켜 걷는다)
    public static int Count => all.Count;

    private WalkGraph graph;
    private Rigidbody2D rb;
    private WalkAgent agent;
    private float speed;
    private bool visitPub;            // 손님인지 (펍 정문이 첫 목적지)
    private int finalExit;            // 마지막에 사라질 맵 끝
    private Step step;
    private Collider2D bodyCollider;
    private PersonLook look;          // 사람 그림 (없으면 임시 네모)
    private Vector2 heading = Vector2.right;
    private float currentSpeed;

    private const float NearbyRange = 1.6f; // 이 거리 안의 행인이 아닌 사람을 본다
    private static readonly List<Collider2D> nearby = new List<Collider2D>();
    private static readonly List<WalkPerson> others = new List<WalkPerson>();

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

        agent = new WalkAgent(graph, crowd, walkSpeed, Random.Range(0.25f, 0.9f), Random.value < 0.5f ? -1f : 1f);
        agent.SetRoute(route);
        agent.Position = agent.StartPoint;
        MoveTo(agent.Position);
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (agent != null) agent.Dispose();
        PubCustomerManager pub = PubCustomerManager.Instance;
        if (pub != null && place >= 0 && (step == Step.PubToPlace || step == Step.PubStaying)) pub.ReleasePlace(place, seated);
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
            case Step.PubToPlace:
                if (WalkPath(pubPath, ref pubIndex, dt))
                {
                    PubCustomerManager pub = PubCustomerManager.Instance;
                    stayTimer = pub != null ? pub.RandomStay() : 20f;
                    step = Step.PubStaying;
                    if (pub != null && seated) pub.SatDown(place, gameObject); // 앉았다: 앞의 놓는 자리가 보인다
                }
                break;
            case Step.PubStaying: StayInPub(dt); break;
            case Step.PubToDoor: if (WalkPath(pubPath, ref pubIndex, dt)) LeavePub(); break;
        }
    }

    // 바깥 길: 걷기 계산은 WalkAgent에 맡긴다
    private void WalkRoute(float dt)
    {
        if (agent.Finished) { Arrive(); return; }

        RoadTraffic traffic = RoadGraph.Instance != null ? RoadGraph.Instance.Traffic : null;
        FindOthers();
        agent.Position = rb.position;
        agent.Step(dt, traffic, others);
        IgnoreCarCollisions(bodyCollider, agent.Position);
        rb.MovePosition(agent.Position);
        heading = agent.Heading;
        currentSpeed = agent.CurrentSpeed;
        if (agent.Finished) Arrive();
    }

    // 행인이 아닌 사람들 (플레이어, 거위, 차 손님): 물리 몸으로 찾는다
    private void FindOthers()
    {
        others.Clear();
        nearby.Clear();
        Physics2D.OverlapCircle(rb.position, NearbyRange, ContactFilter2D.noFilter, nearby);
        foreach (Collider2D col in nearby)
        {
            if (col == null || col.isTrigger || !(col.CompareTag("Player") || col.CompareTag("NPC"))) continue;
            if (col.attachedRigidbody == rb || col.GetComponentInParent<Pedestrian>() != null) continue;
            Rigidbody2D body = col.attachedRigidbody;
            others.Add(new WalkPerson
            {
                position = body != null ? body.position : (Vector2)col.bounds.center,
                velocity = body != null && body.bodyType == RigidbodyType2D.Dynamic ? body.linearVelocity : Vector2.zero,
            });
        }
    }

    // 펍 안 길: 정해진 점들을 곧게 이어 걷는다. 끝에 닿으면 true
    private bool WalkPath(List<Vector2> path, ref int index, float dt)
    {
        Vector2 position = rb.position, start = position;
        float budget = speed * dt;
        while (index < path.Count && budget > 0f)
        {
            float distance = Vector2.Distance(position, path[index]);
            if (distance > budget)
            {
                position = Vector2.MoveTowards(position, path[index], budget);
                break;
            }
            position = path[index];
            budget -= distance;
            index++;
        }
        rb.MovePosition(position);
        Vector2 moved = position - start;
        currentSpeed = moved.magnitude / Mathf.Max(dt, 0.0001f);
        if (moved.sqrMagnitude > 0.000001f) heading = moved.normalized;
        return index >= path.Count;
    }

    /// <summary>
    /// 사람 몸(me)이 차와 겹치면 차 밖으로 밀어낸 자리를 돌려준다 (사람은 차를 밀지 못하고, 차가 사람을 민다). 펍 손님도 쓴다.
    /// </summary>
    public static Vector2 KeepClearOfCars(Collider2D me, Vector2 position)
    {
        IgnoreCarCollisions(me, position);
        RoadTraffic traffic = RoadGraph.Instance != null ? RoadGraph.Instance.Traffic : null;
        return traffic != null ? WalkAgent.PushOutOfCars(traffic, position) : position;
    }

    private static readonly List<Collider2D> carHits = new List<Collider2D>();

    // 사람과 차의 물리 충돌은 끈다: 플레이어가 모는 차(물리로 움직임)가 사람을 벽처럼 여겨 막히지 않게 (차가 사람을 민다)
    private static void IgnoreCarCollisions(Collider2D me, Vector2 position)
    {
        if (me == null) return;
        carHits.Clear();
        Physics2D.OverlapCircle(position, 3f, ContactFilter2D.noFilter, carHits);
        foreach (Collider2D car in carHits)
            if (car != null && !car.isTrigger && car.GetComponentInParent<RoadCar>() != null) Physics2D.IgnoreCollision(me, car, true);
    }

    private void OnDrawGizmos()
    {
        // 왜 서 있는지: 빨강 = 차가 횡단보도를 막고 있다, 노랑 = 같은 횡단보도를 기다리는 사람 뒤에 줄을 섰다,
        // 초록 = 횡단보도를 건너는 중, 하늘색 = 사람 무리에서 제자리걸음을 풀려고 잠깐 지나쳐 걷는 중
        if (agent == null || step != Step.Walking) return;
        Color color;
        if (agent.Waiting == WalkAgent.Wait.Car) color = Color.red;
        else if (agent.Waiting == WalkAgent.Wait.Queue) color = Color.yellow;
        else if (agent.PassingThrough) color = Color.cyan;
        else if (agent.CrossingCommitted) color = Color.green;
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
        agent.Active = false; // 펍 안에 있는 동안은 바깥 행인들이 보지 않는다
        MoveTo(pub.FrontInsideDoor);
        pubIndex = 0;
        step = Step.PubToPlace;
    }

    private void StayInPub(float dt)
    {
        // 술을 주문했으면 다 마시거나 너무 오래 못 받았을 때, 아니면 정한 시간이 지나면 일어난다
        PubCustomerManager pub = PubCustomerManager.Instance;
        bool? ready = seated && pub != null ? pub.ReadyToLeave(place) : null;
        if (ready.HasValue) { if (!ready.Value) return; }
        else
        {
            stayTimer -= dt;
            if (stayTimer > 0f) return;
        }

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
        agent.SetRoute(route);
        agent.Position = rb.position;
        agent.Active = true;
        step = Step.Walking;
    }

    // 문을 지날 때 순간이동한다 (보간 때문에 끌려가 보이지 않게 Transform과 Rigidbody를 함께 옮긴다)
    private void MoveTo(Vector2 point)
    {
        transform.position = point;
        rb.position = point;
    }
}
