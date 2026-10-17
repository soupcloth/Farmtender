using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 걸어 다니는 행인 (임시 네모 모습). 보행 지도(WalkGraph)의 맵 끝에서 나타나 목적지 맵 끝까지 도보를 따라 걷고 사라진다.
/// 도보에서는 진행 방향 오른쪽으로 비켜 걷는다. 횡단보도는 사람이 우선이지만, 이미 횡단보도에 있거나
/// 편하게 서기엔 너무 가까이 달려오는 차가 있으면 그 앞에서 기다린다 (그 밖의 차는 건너는 사람을 보고 선다).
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

    public void Init(WalkGraph walkGraph, List<int> route, int exitNode, bool toPub, Sprite bodySprite, float walkSpeed)
    {
        graph = walkGraph;
        speed = walkSpeed;
        visitPub = toPub;
        finalExit = exitNode;
        sideOffset = Random.Range(0.25f, 0.9f);
        all.Add(this);

        GameObject body = new GameObject("Body");
        body.transform.SetParent(transform, false);
        body.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        body.transform.localScale = new Vector3(0.7f, 1.4f, 1f);
        SpriteRenderer sr = body.AddComponent<SpriteRenderer>();
        sr.sprite = bodySprite;
        sr.color = Colors[Random.Range(0, Colors.Length)];
        sr.sortingOrder = 5;
        gameObject.AddComponent<HeadlightReceiver>().Init(sr); // 차 전조등 빛 안에 들어가면 몸이 밝아진다

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.5f, 0.4f);
        col.offset = new Vector2(0f, 0.2f);

        SetRoute(route);
        Vector2 start = points.Count > 0 ? points[0] : graph.nodes[route[0]].position;
        transform.position = start;
        rb.position = start;
    }

    private void OnDestroy()
    {
        all.Remove(this);
        PubCustomerManager pub = PubCustomerManager.Instance;
        if (pub != null && place >= 0 && (step == Step.PubToPlace || step == Step.PubStaying)) pub.ReleasePlace(place, seated);
    }

    // 지도 위의 길(점 번호들)을 걸어갈 점들로 바꾼다. 선마다 진행 방향 오른쪽으로 sideOffset만큼 비켜 걷는다
    private void SetRoute(List<int> route)
    {
        points.Clear();
        pointEdges.Clear();
        pointIndex = 0;
        crossingCommitted = false;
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

        // 횡단보도에 들어서기 전: 건너도 되는지 본다 (한 번 건너기 시작하면 멈추지 않고 건넌다)
        WalkEdge edge = pointEdges[pointIndex];
        if (edge != null && edge.kind == WalkEdgeKind.Crosswalk && !crossingCommitted)
        {
            RoadGraph roads = RoadGraph.Instance;
            Vector2 a = points[pointIndex - 1], b = points[pointIndex];
            if (roads != null && !graph.IsCrossingSafe(roads.Traffic, a, b))
            {
                currentSpeed = 0f; // 서서 기다린다 (뒤에 오는 사람은 옆으로 비켜 선다)
                return;
            }
            crossingCommitted = true;
        }

        if (WalkPath(points, ref pointIndex, dt, true)) Arrive();
    }

    /// <summary>
    /// 앞에 있는 다른 행인을 보고, 옆으로 비켜설 쪽(+ 오른쪽, - 왼쪽)과 속도 배율을 정한다.
    /// 마주 오는 사람은 서로 자기 오른쪽으로 비켜 지나가고, 같은 쪽으로 가는 앞사람은 내가 더 빠르면 왼쪽으로 앞지르고
    /// 아니면 그 뒤에서 속도를 맞춘다.
    /// </summary>
    private void Avoid(Vector2 position, Vector2 dir, out float push, out float speedScale)
    {
        push = 0f;
        speedScale = 1f;
        Vector2 right = new Vector2(dir.y, -dir.x);
        foreach (Pedestrian other in all)
        {
            if (other == this || other.step != Step.Walking || other.rb == null) continue;
            Vector2 rel = other.rb.position - position;
            if (rel.sqrMagnitude > AvoidRange * AvoidRange) continue;
            float ahead = Vector2.Dot(rel, dir);
            if (ahead < -0.1f) continue;                        // 내 뒤에 있다
            float side = Vector2.Dot(rel, right);
            if (Mathf.Abs(side) > PersonalSpace) continue;      // 옆으로 충분히 떨어져 있다

            bool sameWay = Vector2.Dot(other.heading, dir) > 0.3f && other.currentSpeed > 0.05f;
            if (!sameWay) push += 1f;                           // 마주 오거나 서 있는 사람: 오른쪽으로 비켜 지나간다
            else if (speed > other.currentSpeed + 0.15f) push -= 1f; // 느린 앞사람: 왼쪽으로 앞지른다
            else speedScale = Mathf.Min(speedScale, Mathf.Clamp01((ahead - 0.6f) / 0.6f)); // 뒤에서 따라간다
        }
    }

    // path를 따라 한 걸음 걷는다. 끝에 닿으면 true. onRoute이면 바깥 길(도보·횡단보도)을 걷는 중이다:
    // 다른 행인을 피해 옆으로 비켜서고, 횡단보도로 들어가는 점에 닿으면 멈춰서 다음에 다시 살핀다
    private bool WalkPath(List<Vector2> path, ref int index, float dt, bool onRoute = false)
    {
        Vector2 position = rb.position;
        float budget = speed * dt;
        Vector2 right = Vector2.zero;
        if (onRoute && index < path.Count)
        {
            // 비켜서는 방향은 지금 걷는 구간(앞 점 → 목표 점)의 방향으로 정한다. 내 위치에서 목표를 보는 방향으로 정하면
            // 목표에 가까워질수록 그 방향이 돌아가 옆으로 옮긴 목표도 같이 돌고, 목표 주위를 계속 맴돌게 된다
            Vector2 segment = index > 0 ? path[index] - path[index - 1] : path[index] - position;
            Vector2 dir = segment.sqrMagnitude > 0.0001f ? segment.normalized : heading;
            float push, speedScale;
            Avoid(position, dir, out push, out speedScale);
            bool crossing = index < pointEdges.Count && pointEdges[index] != null && pointEdges[index].kind == WalkEdgeKind.Crosswalk;
            float limit = crossing ? MaxDodge * 0.5f : MaxDodge;
            dodge = Mathf.MoveTowards(dodge, Mathf.Clamp(push, -1f, 1f) * limit, DodgeRate * dt);
            budget *= speedScale;
            right = new Vector2(dir.y, -dir.x);
        }
        Vector2 start = position;
        bool stopAtCrosswalk = onRoute;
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
            if (stopAtCrosswalk)
            {
                crossingCommitted = false;
                if (index < pointEdges.Count && pointEdges[index] != null && pointEdges[index].kind == WalkEdgeKind.Crosswalk) break;
            }
        }
        rb.MovePosition(position);
        Vector2 moved = position - start;
        currentSpeed = moved.magnitude / Mathf.Max(dt, 0.0001f);
        if (moved.sqrMagnitude > 0.000001f) heading = moved.normalized;
        return index >= path.Count;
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
