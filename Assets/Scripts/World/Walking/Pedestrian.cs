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
            if (roads != null && !graph.IsCrossingSafe(roads.Traffic, a, b)) return;
            crossingCommitted = true;
        }

        if (WalkPath(points, ref pointIndex, dt, true)) Arrive();
    }

    // path를 따라 한 걸음 걷는다. 끝에 닿으면 true. stopAtCrosswalk이면 횡단보도로 들어가는 점에 닿을 때 멈춰서 다음에 다시 살핀다
    private bool WalkPath(List<Vector2> path, ref int index, float dt, bool stopAtCrosswalk = false)
    {
        Vector2 position = rb.position;
        float budget = speed * dt;
        while (index < path.Count && budget > 0f)
        {
            Vector2 target = path[index];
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
