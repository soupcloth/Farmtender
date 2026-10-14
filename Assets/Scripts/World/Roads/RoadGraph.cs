using System;
using System.Collections.Generic;
using UnityEngine;

public enum RoadNodeKind
{
    Entry,            // 맵 가장자리: 차가 들어오는 곳
    Exit,             // 맵 가장자리: 차가 나가는 곳
    StopLine,         // 교차로 앞 정지선 (교차로로 들어가는 차선의 끝)
    IntersectionExit, // 교차로를 빠져나온 자리 (교차로에서 나가는 차선의 시작)
}

public enum RoadLaneKind
{
    Road,      // 도로 위의 곧은 차선
    Connector, // 교차로 안에서 정지선과 나가는 차선을 잇는 길 (직진, 좌회전, 우회전)
}

public enum RoadTurn { Straight, Left, Right }

public enum RoadAccessKind
{
    PubEntrance, // 펍 주차장으로 들어가는 자리
    PubExit,     // 펍 주차장에서 도로로 나오는 자리
}

/// <summary>차선의 끝점. 차선들은 지점에서 만나고 갈라진다.</summary>
[Serializable]
public class RoadNode
{
    public Vector2 position;
    public RoadNodeKind kind;
    [Tooltip("이 지점이 속한 교차로 번호 (없으면 -1)")]
    public int intersection = -1;
}

/// <summary>한 방향으로만 달리는 차선 한 토막. from 지점에서 to 지점으로 간다.</summary>
[Serializable]
public class RoadLane
{
    public int from;
    public int to;
    public RoadLaneKind kind;
    [Tooltip("교차로 안의 길일 때 어느 쪽으로 도는지 (깜빡이, 양보 판단에 쓴다)")]
    public RoadTurn turn;
    [Tooltip("이 차선이 속한 교차로 번호 (도로 위 차선은 -1)")]
    public int intersection = -1;
    [Tooltip("차선 중앙을 따라가는 점들 (곧은 차선은 2개, 회전 길은 원호를 따라 여러 개)")]
    public List<Vector2> points = new List<Vector2>();
    public float length;
}

/// <summary>차선 중간에 있는 드나드는 자리 (예: 펍 주차장 입구). 지점이 아니라 차선 위의 위치로 적는다.</summary>
[Serializable]
public class RoadAccess
{
    public RoadAccessKind kind;
    public int lane;
    [Tooltip("차선 시작점에서 이 자리까지의 거리")]
    public float distance;
    public Vector2 position;
}

[Serializable]
public class RoadIntersection
{
    public Vector2 center;
    [Tooltip("교차로 중심에서 정지선까지의 거리")]
    public float stopDistance;
}

/// <summary>
/// 도로 지도: 차선(한 방향으로 달리는 길)과 그 연결을 담는다. 차는 이 지도를 보고 목적지까지의 길을 정하고 따라간다.
/// 내용은 RoadGraphBuilder가 도로 배치로부터 만들어 넣는다 (씬 생성 도구가 호출).
/// 씬 화면에서 기즈모를 켜면 차선, 방향, 지점 종류가 그려진다.
/// </summary>
public partial class RoadGraph : MonoBehaviour
{
    public static RoadGraph Instance { get; private set; }

    [Tooltip("차선 중앙에서 이 거리 안이면 도로 위로 본다")]
    public float laneHalfWidth = 1.3f;

    public List<RoadNode> nodes = new List<RoadNode>();
    public List<RoadLane> lanes = new List<RoadLane>();
    public List<RoadAccess> accesses = new List<RoadAccess>();
    public List<RoadIntersection> intersections = new List<RoadIntersection>();

    // 지점마다 거기서 출발하는 차선 목록 (필요할 때 한 번 만든다)
    [NonSerialized] private List<int>[] outgoing;
    [NonSerialized] private RoadTraffic traffic;

    /// <summary>이 지도 위를 달리는 차들의 교통 관리 (앞차 찾기, 교차로 진입 순서).</summary>
    public RoadTraffic Traffic => traffic ?? (traffic = new RoadTraffic(this));

    private void Awake()
    {
        Instance = this;
        outgoing = null;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>지도 내용을 바꾼 뒤에 부른다 (연결 목록을 다시 만들게 한다).</summary>
    public void MarkChanged()
    {
        outgoing = null;
    }

    /// <summary>이 지점에서 출발하는 차선들.</summary>
    public IReadOnlyList<int> OutgoingLanes(int node)
    {
        if (outgoing == null || outgoing.Length != nodes.Count)
        {
            outgoing = new List<int>[nodes.Count];
            for (int i = 0; i < outgoing.Length; i++) outgoing[i] = new List<int>();
            for (int i = 0; i < lanes.Count; i++)
            {
                int from = lanes[i].from;
                if (from >= 0 && from < outgoing.Length) outgoing[from].Add(i);
            }
        }
        return node >= 0 && node < outgoing.Length ? outgoing[node] : (IReadOnlyList<int>)Array.Empty<int>();
    }

    /// <summary>이 종류의 지점들 (예: 차가 들어오는 곳 전부).</summary>
    public List<int> NodesOfKind(RoadNodeKind kind)
    {
        List<int> result = new List<int>();
        for (int i = 0; i < nodes.Count; i++)
            if (nodes[i].kind == kind) result.Add(i);
        return result;
    }

    /// <summary>차선 시작점에서 distance만큼 간 자리.</summary>
    public Vector2 PointAt(int lane, float distance)
    {
        Vector2 point, direction;
        Sample(lane, distance, out point, out direction);
        return point;
    }

    /// <summary>차선 시작점에서 distance만큼 간 자리에서의 진행 방향.</summary>
    public Vector2 DirectionAt(int lane, float distance)
    {
        Vector2 point, direction;
        Sample(lane, distance, out point, out direction);
        return direction;
    }

    /// <summary>차선 시작점에서 distance만큼 간 자리와 그곳의 진행 방향. 범위를 벗어나면 양 끝으로 맞춘다.</summary>
    public void Sample(int lane, float distance, out Vector2 point, out Vector2 direction)
    {
        point = Vector2.zero;
        direction = Vector2.up;
        if (lane < 0 || lane >= lanes.Count) return;

        List<Vector2> pts = lanes[lane].points;
        if (pts.Count == 0) return;
        point = pts[0];
        if (pts.Count == 1) return;

        float remaining = Mathf.Max(0f, distance);
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 delta = pts[i] - pts[i - 1];
            float segment = delta.magnitude;
            if (segment < 0.0001f) continue;

            direction = delta / segment;
            if (remaining <= segment || i == pts.Count - 1)
            {
                point = pts[i - 1] + direction * Mathf.Min(remaining, segment);
                return;
            }
            remaining -= segment;
        }
    }

    /// <summary>
    /// 한 차선 위에서 pos에 가장 가까운 자리를 찾는다.
    /// distance = 차선 시작점에서 그 자리까지의 거리, lateral = 차선 중앙에서 벗어난 거리(진행 방향의 왼쪽이 +).
    /// </summary>
    public void Project(int lane, Vector2 pos, out float distance, out float lateral)
    {
        distance = 0f;
        lateral = 0f;
        if (lane < 0 || lane >= lanes.Count) return;

        List<Vector2> pts = lanes[lane].points;
        if (pts.Count < 2) return;

        float best = float.MaxValue;
        float walked = 0f;
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 delta = pts[i] - pts[i - 1];
            float segment = delta.magnitude;
            if (segment < 0.0001f) continue;

            Vector2 dir = delta / segment;
            float along = Mathf.Clamp(Vector2.Dot(pos - pts[i - 1], dir), 0f, segment);
            Vector2 offset = pos - (pts[i - 1] + dir * along);
            float sqr = offset.sqrMagnitude;
            if (sqr < best)
            {
                best = sqr;
                distance = walked + along;
                lateral = dir.x * offset.y - dir.y * offset.x; // 진행 방향의 왼쪽이 +
            }
            walked += segment;
        }
    }

    /// <summary>
    /// pos에서 가장 가까운 차선을 찾는다. heading을 주면(0이 아니면) 그 방향과 반대로 달리는 차선은 고르지 않는다.
    /// 찾으면 true (maxDistance보다 먼 차선밖에 없으면 false).
    /// </summary>
    public bool TryFindNearestLane(Vector2 pos, Vector2 heading, float maxDistance, out int lane, out float distance, out float lateral)
    {
        lane = -1;
        distance = 0f;
        lateral = 0f;
        bool useHeading = heading.sqrMagnitude > 0.0001f;
        if (useHeading) heading.Normalize();

        float best = maxDistance;
        for (int i = 0; i < lanes.Count; i++)
        {
            float d, l;
            Project(i, pos, out d, out l);

            // 끝점 너머로 벗어난 경우까지 포함한 실제 거리
            float actual = Vector2.Distance(pos, PointAt(i, d));
            if (actual > best) continue;
            if (useHeading && Vector2.Dot(DirectionAt(i, d), heading) < 0.3f) continue;

            best = actual;
            lane = i;
            distance = d;
            lateral = l;
        }
        return lane >= 0;
    }

    /// <summary>이 자리가 도로 위인지 (어느 차선에서든 laneHalfWidth 안이면 도로).</summary>
    public bool IsOnRoad(Vector2 pos)
    {
        int lane;
        float distance, lateral;
        return TryFindNearestLane(pos, Vector2.zero, laneHalfWidth, out lane, out distance, out lateral);
    }

    /// <summary>
    /// 지도가 제대로 이어져 있는지 확인한다: 차가 들어오는 모든 곳에서 나가는 모든 곳까지 갈 수 있어야 하고,
    /// 끝이 막힌 차선(나가는 곳이 아닌데 이어지는 차선이 없는 지점)이 없어야 한다.
    /// 단, 들어온 바로 그 도로 끝으로 되돌아 나가는 길(유턴)은 없어도 된다.
    /// 문제가 없으면 true. report에는 요약과 문제 목록이 담긴다.
    /// </summary>
    public bool Validate(out string report)
    {
        MarkChanged();
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        List<int> entries = NodesOfKind(RoadNodeKind.Entry);
        List<int> exits = NodesOfKind(RoadNodeKind.Exit);
        int connectors = 0;
        foreach (RoadLane lane in lanes)
            if (lane.kind == RoadLaneKind.Connector) connectors++;

        sb.Append("지점 ").Append(nodes.Count).Append("개, 차선 ").Append(lanes.Count).Append("개 (교차로 안 ").Append(connectors)
          .Append("개), 교차로 ").Append(intersections.Count).Append("개, 들어오는 곳 ").Append(entries.Count)
          .Append("개, 나가는 곳 ").Append(exits.Count).Append("개, 드나드는 자리 ").Append(accesses.Count).Append("개");

        bool ok = true;
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].kind != RoadNodeKind.Exit && OutgoingLanes(i).Count == 0)
            {
                ok = false;
                sb.Append("\n문제: 지점 ").Append(i).Append(' ').Append(nodes[i].position).Append("에서 이어지는 차선이 없다");
            }
        }

        foreach (int entry in entries)
        {
            HashSet<int> reached = ReachableFrom(entry);
            foreach (int exit in exits)
            {
                if (reached.Contains(exit)) continue;
                // 같은 도로 끝의 반대 차선: 유턴을 해야만 갈 수 있으므로 못 가도 문제가 아니다
                if (Vector2.Distance(nodes[entry].position, nodes[exit].position) < laneHalfWidth * 3f) continue;
                ok = false;
                sb.Append("\n문제: 들어오는 곳 ").Append(entry).Append(' ').Append(nodes[entry].position)
                  .Append("에서 나가는 곳 ").Append(exit).Append(' ').Append(nodes[exit].position).Append("까지 갈 수 없다");
            }
        }

        report = sb.ToString();
        return ok;
    }

    // 이 지점에서 차선을 따라 갈 수 있는 모든 지점
    private HashSet<int> ReachableFrom(int start)
    {
        HashSet<int> seen = new HashSet<int> { start };
        Queue<int> queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int node = queue.Dequeue();
            foreach (int lane in OutgoingLanes(node))
            {
                int next = lanes[lane].to;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        return seen;
    }
}
