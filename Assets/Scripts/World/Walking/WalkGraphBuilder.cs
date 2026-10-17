using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도로 배치로부터 보행 지도를 만든다. 도로(가로·세로 직선)마다 양옆으로 도보 가운데 줄을 긋고,
/// 줄이 다른 도로의 차도를 지나는 구간은 횡단보도, 줄끼리 만나는 곳은 갈림점, 맵 끝은 드나드는 곳으로 만든다.
/// 도로 밖에 그어진 횡단보도(예: 펍 주차장 입구·출구 통로)와 펍 정문으로 가는 길도 더할 수 있다.
/// </summary>
public class WalkGraphBuilder
{
    /// <summary>도로 중심선에서 도보 가운데 줄까지의 거리.</summary>
    public float sidewalkOffset = 4f;
    /// <summary>차도 폭의 절반 (도보 줄이 이 안을 지나면 횡단보도).</summary>
    public float roadHalfWidth = 2.5f;

    private struct Road { public Vector2 a, b; }
    private struct Span { public Vector2 center; public float halfWidth; }
    private struct Line { public Vector2 origin, dir; public float length; }
    private readonly List<Road> roads = new List<Road>();
    private readonly List<Span> extraCrosswalks = new List<Span>();
    private readonly List<KeyValuePair<Vector2, Vector2>> doors = new List<KeyValuePair<Vector2, Vector2>>();

    /// <summary>도로 하나 (가로 또는 세로 직선). 양 끝은 맵 끝이다.</summary>
    public void AddRoad(Vector2 a, Vector2 b) { roads.Add(new Road { a = a, b = b }); }

    /// <summary>도보 줄 위에서 center를 가운데로 폭 halfWidth*2만큼을 횡단보도로 만든다 (차가 지나가는 통로).</summary>
    public void AddCrosswalk(Vector2 center, float halfWidth) { extraCrosswalks.Add(new Span { center = center, halfWidth = halfWidth }); }

    /// <summary>도보 줄 위의 attach에서 펍 정문 앞(door)까지 가는 길.</summary>
    public void AddPubDoor(Vector2 attach, Vector2 door) { doors.Add(new KeyValuePair<Vector2, Vector2>(attach, door)); }

    public void BuildInto(WalkGraph graph)
    {
        graph.Clear();

        // 1. 도로마다 양옆 도보 줄
        List<Line> lines = new List<Line>();
        foreach (Road road in roads)
        {
            Vector2 dir = (road.b - road.a).normalized;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float length = Vector2.Distance(road.a, road.b);
            foreach (float s in new[] { 1f, -1f })
                lines.Add(new Line { origin = road.a + side * (sidewalkOffset * s), dir = dir, length = length });
        }

        // 2. 줄마다 끊어서 점과 선을 만든다
        Dictionary<long, int> nodeAt = new Dictionary<long, int>();
        foreach (Line line in lines) AddLine(graph, nodeAt, line, Cuts(line, lines));

        // 3. 펍 정문 길
        foreach (KeyValuePair<Vector2, Vector2> door in doors)
        {
            int attach = graph.NearestNode(door.Key);
            int doorNode = graph.AddNode(door.Value, WalkNodeKind.PubDoor);
            graph.AddEdge(attach, doorNode, WalkEdgeKind.DoorPath);
        }
    }

    // 줄을 끊는 자리: 양 끝, 다른 줄과 만나는 곳, 다른 도로 차도의 가장자리, 통로 횡단보도의 양 끝, 정문 길이 붙는 곳
    private List<float> Cuts(Line line, List<Line> lines)
    {
        List<float> cuts = new List<float> { 0f, line.length };
        foreach (Line other in lines)
        {
            float t;
            if (Intersect(line, other, out t)) cuts.Add(t);
        }
        foreach (Road road in roads)
        {
            Vector2 rd = (road.b - road.a).normalized;
            if (Mathf.Abs(Vector2.Dot(rd, line.dir)) > 0.5f) continue; // 나란한 도로 (자기 도로)
            Vector2 normal = new Vector2(-rd.y, rd.x);
            float denom = Vector2.Dot(line.dir, normal);
            if (Mathf.Abs(denom) < 0.001f) continue;
            float center = Vector2.Dot(road.a - line.origin, normal) / denom;
            cuts.Add(center - roadHalfWidth / Mathf.Abs(denom));
            cuts.Add(center + roadHalfWidth / Mathf.Abs(denom));
        }
        foreach (Span span in extraCrosswalks)
        {
            float t = Vector2.Dot(span.center - line.origin, line.dir);
            if (!OnLine(line, span.center, t)) continue;
            cuts.Add(t - span.halfWidth);
            cuts.Add(t + span.halfWidth);
        }
        foreach (KeyValuePair<Vector2, Vector2> door in doors)
        {
            float t = Vector2.Dot(door.Key - line.origin, line.dir);
            if (OnLine(line, door.Key, t)) cuts.Add(t);
        }

        cuts.RemoveAll(t => t < -0.001f || t > line.length + 0.001f);
        cuts.Sort();
        return cuts;
    }

    private void AddLine(WalkGraph graph, Dictionary<long, int> nodeAt, Line line, List<float> cuts)
    {
        int prevNode = -1;
        float prevT = 0f;
        foreach (float t in cuts)
        {
            if (prevNode >= 0 && t - prevT < 0.05f) continue; // 거의 같은 자리
            Vector2 p = line.origin + line.dir * t;
            bool end = t < 0.001f || t > line.length - 0.001f;
            int node = NodeAt(graph, nodeAt, p, end ? WalkNodeKind.End : WalkNodeKind.Junction);
            if (prevNode >= 0 && prevNode != node && graph.EdgeBetween(prevNode, node) == null)
            {
                Vector2 mid = line.origin + line.dir * ((prevT + t) * 0.5f);
                graph.AddEdge(prevNode, node, IsCrossing(mid, line.dir) ? WalkEdgeKind.Crosswalk : WalkEdgeKind.Sidewalk);
            }
            prevNode = node;
            prevT = t;
        }
    }

    // 이 점(줄 위의 한가운데 점)이 차도나 통로 횡단보도 안인지
    private bool IsCrossing(Vector2 mid, Vector2 lineDir)
    {
        foreach (Road road in roads)
        {
            Vector2 rd = (road.b - road.a).normalized;
            if (Mathf.Abs(Vector2.Dot(rd, lineDir)) > 0.5f) continue;
            Vector2 normal = new Vector2(-rd.y, rd.x);
            if (Mathf.Abs(Vector2.Dot(mid - road.a, normal)) < roadHalfWidth) return true;
        }
        foreach (Span span in extraCrosswalks)
            if (Vector2.Distance(mid, span.center) < span.halfWidth + 0.01f) return true;
        return false;
    }

    private static bool OnLine(Line line, Vector2 p, float t)
    {
        if (t < -0.01f || t > line.length + 0.01f) return false;
        return Vector2.Distance(line.origin + line.dir * t, p) < 0.3f;
    }

    // 두 줄이 만나는 곳 (line 위의 거리 t). 나란하면 false
    private static bool Intersect(Line line, Line other, out float t)
    {
        t = 0f;
        float cross = line.dir.x * other.dir.y - line.dir.y * other.dir.x;
        if (Mathf.Abs(cross) < 0.001f) return false;
        Vector2 d = other.origin - line.origin;
        t = (d.x * other.dir.y - d.y * other.dir.x) / cross;
        float s = (d.x * line.dir.y - d.y * line.dir.x) / cross;
        return t >= -0.001f && t <= line.length + 0.001f && s >= -0.001f && s <= other.length + 0.001f;
    }

    // 같은 자리(0.05칸 안)의 점은 하나로 쓴다
    private static int NodeAt(WalkGraph graph, Dictionary<long, int> nodeAt, Vector2 p, WalkNodeKind kind)
    {
        long key = ((long)Mathf.RoundToInt(p.x * 20f) << 32) ^ (uint)Mathf.RoundToInt(p.y * 20f);
        int node;
        if (nodeAt.TryGetValue(key, out node)) return node;
        node = graph.AddNode(p, kind);
        nodeAt[key] = node;
        return node;
    }
}
