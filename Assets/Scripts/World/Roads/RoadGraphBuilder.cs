using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도로 배치(도로 중심선들)로부터 도로 지도(RoadGraph)를 만든다.
/// 도로마다 양방향 차선을 하나씩 깔고(우측 통행), 도로가 만나는 곳을 교차로로 삼아
/// 정지선에서 차선을 끊은 뒤 교차로 안에 직진·좌회전·우회전 길을 잇는다.
/// 맵을 넓힐 때는 AddRoad로 도로만 추가하면 교차로와 연결은 알아서 만들어진다.
/// </summary>
public class RoadGraphBuilder
{
    /// <summary>도로 중심선에서 차선 중앙까지의 거리.</summary>
    public float laneOffset = 1.25f;
    /// <summary>교차로 중심에서 정지선까지의 거리.</summary>
    public float stopDistance = 5.5f;
    /// <summary>회전 길의 원호를 몇 토막으로 나눌지.</summary>
    public int arcSegments = 12;

    private const float MinLaneLength = 0.5f;

    private class Road
    {
        public Vector2 a, b, dir;
        public float length;
        public readonly List<KeyValuePair<float, int>> cuts = new List<KeyValuePair<float, int>>(); // (a에서의 거리, 교차로 번호)
    }

    // 교차로에서 한쪽으로 뻗은 도로. dir은 교차로 중심에서 바깥을 향한다
    private class Arm
    {
        public Vector2 dir;
        public int inNode = -1;  // 이쪽에서 교차로로 들어오는 차선의 끝 (정지선)
        public int outNode = -1; // 교차로에서 이쪽으로 나가는 차선의 시작
    }

    private struct AccessRequest
    {
        public Vector2 point;
        public RoadAccessKind kind;
    }

    private readonly List<Road> roads = new List<Road>();
    private readonly List<AccessRequest> accessRequests = new List<AccessRequest>();

    private readonly List<RoadNode> nodes = new List<RoadNode>();
    private readonly List<RoadLane> lanes = new List<RoadLane>();
    private readonly List<RoadAccess> accesses = new List<RoadAccess>();
    private readonly List<RoadIntersection> intersections = new List<RoadIntersection>();
    private readonly List<List<Arm>> arms = new List<List<Arm>>();

    /// <summary>양방향 도로 하나를 추가한다 (a, b는 도로 중심선의 양 끝).</summary>
    public void AddRoad(Vector2 a, Vector2 b)
    {
        float length = Vector2.Distance(a, b);
        if (length < MinLaneLength) return;
        roads.Add(new Road { a = a, b = b, dir = (b - a) / length, length = length });
    }

    /// <summary>도로 옆의 드나드는 자리(예: 주차장 입구)를 추가한다. point 근처를 지나는 차선마다 자리가 하나씩 생긴다.</summary>
    public void AddAccess(Vector2 point, RoadAccessKind kind)
    {
        accessRequests.Add(new AccessRequest { point = point, kind = kind });
    }

    /// <summary>지금까지 추가한 도로로 지도를 만들어 graph에 넣는다 (graph의 기존 내용은 지운다).</summary>
    public void BuildInto(RoadGraph graph)
    {
        nodes.Clear();
        lanes.Clear();
        accesses.Clear();
        intersections.Clear();
        arms.Clear();
        foreach (Road road in roads) road.cuts.Clear();

        FindIntersections();
        foreach (Road road in roads)
        {
            BuildLanes(road, 1f);  // a → b 방향 차선
            BuildLanes(road, -1f); // b → a 방향 차선
        }
        for (int k = 0; k < intersections.Count; k++) BuildConnectors(k);
        BuildAccesses();

        graph.nodes = new List<RoadNode>(nodes);
        graph.lanes = new List<RoadLane>(lanes);
        graph.accesses = new List<RoadAccess>(accesses);
        graph.intersections = new List<RoadIntersection>(intersections);
        graph.laneHalfWidth = laneOffset + 0.05f;
        graph.MarkChanged();
    }

    private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

    // 나란하지 않은 두 도로의 중심선이 만나는 곳마다 교차로를 만든다
    private void FindIntersections()
    {
        for (int i = 0; i < roads.Count; i++)
        {
            for (int j = i + 1; j < roads.Count; j++)
            {
                Road p = roads[i], q = roads[j];
                float denom = Cross(p.dir, q.dir);
                if (Mathf.Abs(denom) < 0.3f) continue; // 나란한(또는 거의 나란한) 도로

                Vector2 between = q.a - p.a;
                float t = Cross(between, q.dir) / denom;
                float s = Cross(between, p.dir) / denom;
                if (t < -0.01f || t > p.length + 0.01f || s < -0.01f || s > q.length + 0.01f) continue;

                Vector2 center = p.a + p.dir * t;
                int index = intersections.FindIndex(x => Vector2.Distance(x.center, center) < 0.5f);
                if (index < 0)
                {
                    index = intersections.Count;
                    intersections.Add(new RoadIntersection { center = center, stopDistance = stopDistance });
                    arms.Add(new List<Arm>());
                }
                AddCut(p, t, index);
                AddCut(q, s, index);
            }
        }
    }

    private static void AddCut(Road road, float t, int intersection)
    {
        foreach (KeyValuePair<float, int> cut in road.cuts)
            if (cut.Value == intersection) return;
        road.cuts.Add(new KeyValuePair<float, int>(t, intersection));
    }

    private Arm GetArm(int intersection, Vector2 dir)
    {
        foreach (Arm arm in arms[intersection])
            if (Vector2.Dot(arm.dir, dir) > 0.99f) return arm;

        Arm created = new Arm { dir = dir };
        arms[intersection].Add(created);
        return created;
    }

    private int AddNode(Vector2 position, RoadNodeKind kind, int intersection)
    {
        nodes.Add(new RoadNode { position = position, kind = kind, intersection = intersection });
        return nodes.Count - 1;
    }

    private void AddLane(int from, int to, RoadLaneKind kind, RoadTurn turn, int intersection, List<Vector2> points)
    {
        float length = 0f;
        for (int i = 1; i < points.Count; i++) length += Vector2.Distance(points[i - 1], points[i]);
        lanes.Add(new RoadLane { from = from, to = to, kind = kind, turn = turn, intersection = intersection, points = points, length = length });
    }

    /// <summary>
    /// 도로의 한 방향 차선을 깐다 (sign = +1이면 a→b, -1이면 b→a). 진행 방향의 오른쪽으로 laneOffset만큼 치우친다.
    /// 교차로를 만날 때마다 정지선에서 끊고, 교차로를 지난 자리에서 다시 시작한다.
    /// </summary>
    private void BuildLanes(Road road, float sign)
    {
        Vector2 travel = road.dir * sign;
        Vector2 right = new Vector2(travel.y, -travel.x);
        Vector2 origin = (sign > 0f ? road.a : road.b) + right * laneOffset;

        // 교차로들을 달리는 순서대로 (출발점에서의 거리 순)
        List<KeyValuePair<float, int>> cuts = new List<KeyValuePair<float, int>>();
        foreach (KeyValuePair<float, int> cut in road.cuts)
            cuts.Add(new KeyValuePair<float, int>(sign > 0f ? cut.Key : road.length - cut.Key, cut.Value));
        cuts.Sort((x, y) => x.Key.CompareTo(y.Key));

        const int MakeEntry = -1, None = -2;
        int startNode = MakeEntry; // 이번 토막의 시작 지점 (MakeEntry면 맵 가장자리에서 시작하는 토막)
        float segStart = 0f;

        foreach (KeyValuePair<float, int> cut in cuts)
        {
            int k = cut.Value;
            float segEnd = cut.Key - stopDistance;
            if (startNode != None && segEnd - segStart > MinLaneLength)
            {
                int from = startNode >= 0 ? startNode : AddNode(origin + travel * segStart, RoadNodeKind.Entry, -1);
                int to = AddNode(origin + travel * segEnd, RoadNodeKind.StopLine, k);
                AddLane(from, to, RoadLaneKind.Road, RoadTurn.Straight, -1, new List<Vector2> { nodes[from].position, nodes[to].position });
                GetArm(k, -travel).inNode = to;
            }

            // 교차로를 지난 자리에서 다음 토막을 시작한다 (도로가 교차로에서 끝나면 다음 토막은 없다)
            segStart = cut.Key + stopDistance;
            if (road.length - segStart > MinLaneLength)
            {
                startNode = AddNode(origin + travel * segStart, RoadNodeKind.IntersectionExit, k);
                GetArm(k, travel).outNode = startNode;
            }
            else
            {
                startNode = None;
            }
        }

        // 마지막 토막: 맵 가장자리까지
        if (startNode != None && road.length - segStart > MinLaneLength)
        {
            int from = startNode >= 0 ? startNode : AddNode(origin + travel * segStart, RoadNodeKind.Entry, -1);
            int to = AddNode(origin + travel * road.length, RoadNodeKind.Exit, -1);
            AddLane(from, to, RoadLaneKind.Road, RoadTurn.Straight, -1, new List<Vector2> { nodes[from].position, nodes[to].position });
        }
    }

    /// <summary>
    /// 교차로 안의 길을 잇는다: 들어오는 정지선마다, 다른 쪽으로 나가는 차선 시작점까지.
    /// 직진은 직선, 회전은 두 차선에 접하는 원호로 만든다 (유턴은 만들지 않는다).
    /// </summary>
    private void BuildConnectors(int k)
    {
        foreach (Arm from in arms[k])
        {
            if (from.inNode < 0) continue;
            foreach (Arm to in arms[k])
            {
                if (to == from || to.outNode < 0) continue;

                Vector2 inDir = -from.dir;
                Vector2 outDir = to.dir;
                Vector2 pIn = nodes[from.inNode].position;
                Vector2 pOut = nodes[to.outNode].position;
                float cross = Cross(inDir, outDir);
                float dot = Vector2.Dot(inDir, outDir);

                List<Vector2> points = new List<Vector2> { pIn };
                RoadTurn turn = RoadTurn.Straight;

                if (dot < 0.99f)
                {
                    turn = cross > 0f ? RoadTurn.Left : RoadTurn.Right;

                    // 모퉁이: 들어오는 차선의 연장선과 나가는 차선의 연장선이 만나는 곳
                    float t1 = Mathf.Abs(cross) > 0.0001f ? Cross(pOut - pIn, outDir) / cross : 0f;
                    Vector2 corner = pIn + inDir * t1;
                    float t2 = Vector2.Dot(pOut - corner, outDir);

                    if (t1 > 0.05f && t2 > 0.05f)
                    {
                        // 두 차선에 접하는 원호. 반지름은 모퉁이까지의 거리 중 짧은 쪽
                        float radius = Mathf.Min(t1, t2);
                        Vector2 arcStart = corner - inDir * radius;
                        Vector2 normal = cross > 0f ? new Vector2(-inDir.y, inDir.x) : new Vector2(inDir.y, -inDir.x);
                        Vector2 arcCenter = arcStart + normal * radius;
                        Vector2 spoke = arcStart - arcCenter;
                        float angle = Mathf.Atan2(cross, dot); // 도는 각도 (왼쪽이 +)

                        if (t1 - radius > 0.01f) points.Add(arcStart);
                        for (int i = 1; i <= arcSegments; i++)
                        {
                            float a = angle * i / arcSegments;
                            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                            points.Add(arcCenter + new Vector2(spoke.x * cos - spoke.y * sin, spoke.x * sin + spoke.y * cos));
                        }
                        if (t2 - radius <= 0.01f) points.RemoveAt(points.Count - 1); // 원호의 끝이 곧 도착점
                    }
                }

                points.Add(pOut);
                AddLane(from.inNode, to.outNode, RoadLaneKind.Connector, turn, k, points);
            }
        }
    }

    // 드나드는 자리: 요청한 지점 근처를 지나는 도로 차선마다 하나씩 만든다
    private void BuildAccesses()
    {
        foreach (AccessRequest request in accessRequests)
        {
            for (int i = 0; i < lanes.Count; i++)
            {
                RoadLane lane = lanes[i];
                if (lane.kind != RoadLaneKind.Road || lane.length < 0.0001f) continue;

                Vector2 start = lane.points[0];
                Vector2 dir = (lane.points[lane.points.Count - 1] - start) / lane.length;
                float along = Vector2.Dot(request.point - start, dir);
                if (along <= 0f || along >= lane.length) continue;

                Vector2 onLane = start + dir * along;
                if (Vector2.Distance(onLane, request.point) > laneOffset + 0.6f) continue;

                accesses.Add(new RoadAccess { kind = request.kind, lane = i, distance = along, position = onLane });
            }
        }
    }
}
