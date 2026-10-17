using System.Collections.Generic;
using UnityEngine;

public enum WalkNodeKind
{
    Junction, // 도보 줄이 만나거나 꺾이는 곳, 횡단보도 양 끝
    End,      // 맵 끝 (행인이 나타나고 사라지는 곳)
    PubDoor,  // 펍 정문 앞
}

public enum WalkEdgeKind
{
    Sidewalk,  // 도보
    Crosswalk, // 횡단보도 (차가 다니는 길을 건넌다)
    DoorPath,  // 도보에서 펍 정문까지
}

[System.Serializable]
public class WalkNode
{
    public Vector2 position;
    public WalkNodeKind kind;
}

[System.Serializable]
public class WalkEdge
{
    public int a, b;
    public WalkEdgeKind kind;
    public float length;
    [System.NonSerialized] public int crosswalk = -1; // 교통 관리에 등록된 횡단보도 번호 (횡단보도가 아니면 -1)
}

/// <summary>
/// 보행 지도: 도보 가운데 선, 횡단보도, 맵 끝, 펍 정문을 점과 선으로 이은 것 (도로 지도의 사람용).
/// 행인(Pedestrian)은 이 지도에서 길을 찾아 걷는다. WalkGraphBuilder가 도로 배치로부터 만든다.
/// 물리·Transform을 쓰지 않는 계산만 있어서 Unity 없이 시뮬레이션으로 검증할 수 있다.
/// </summary>
public partial class WalkGraph : MonoBehaviour
{
    public static WalkGraph Instance { get; private set; }

    public List<WalkNode> nodes = new List<WalkNode>();
    public List<WalkEdge> edges = new List<WalkEdge>();
    [Tooltip("횡단보도의 폭 절반 (사람이 건너는 방향과 직각). 차는 사람이 건너려는 이 범위 앞에서 서고, 사람은 차 몸이 이 안에 있으면 기다린다")]
    public float crosswalkHalfWidth = 1.4f;

    private List<List<int>> adjacency; // 점마다 닿는 선 번호
    private RoadTraffic registeredTraffic; // 횡단보도를 등록한 교통 관리

    private void Awake()
    {
        if (Instance == null || Instance == this) Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Clear()
    {
        nodes.Clear();
        edges.Clear();
        adjacency = null;
    }

    public int AddNode(Vector2 position, WalkNodeKind kind)
    {
        nodes.Add(new WalkNode { position = position, kind = kind });
        adjacency = null;
        return nodes.Count - 1;
    }

    public int AddEdge(int a, int b, WalkEdgeKind kind)
    {
        edges.Add(new WalkEdge { a = a, b = b, kind = kind, length = Vector2.Distance(nodes[a].position, nodes[b].position) });
        adjacency = null;
        return edges.Count - 1;
    }

    private List<List<int>> Adjacency()
    {
        if (adjacency != null && adjacency.Count == nodes.Count) return adjacency;
        adjacency = new List<List<int>>();
        for (int i = 0; i < nodes.Count; i++) adjacency.Add(new List<int>());
        for (int e = 0; e < edges.Count; e++)
        {
            adjacency[edges[e].a].Add(e);
            adjacency[edges[e].b].Add(e);
        }
        return adjacency;
    }

    public List<int> NodesOfKind(WalkNodeKind kind)
    {
        List<int> result = new List<int>();
        for (int i = 0; i < nodes.Count; i++) if (nodes[i].kind == kind) result.Add(i);
        return result;
    }

    /// <summary>두 점을 잇는 선 (없으면 null).</summary>
    public WalkEdge EdgeBetween(int a, int b)
    {
        foreach (int e in Adjacency()[a])
            if ((edges[e].a == a && edges[e].b == b) || (edges[e].a == b && edges[e].b == a)) return edges[e];
        return null;
    }

    public int NearestNode(Vector2 position)
    {
        int best = -1;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < nodes.Count; i++)
        {
            float sqr = (nodes[i].position - position).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = i; }
        }
        return best;
    }

    /// <summary>
    /// from에서 to까지 가장 짧은 길(지나는 점들의 순서, 양 끝 포함)을 찾는다. 횡단보도는 조금 멀게 쳐서
    /// 같은 거리면 도보로 돌아가는 길을 고른다. 길이 없으면 false.
    /// </summary>
    public bool FindRoute(int from, int to, List<int> route)
    {
        route.Clear();
        if (from < 0 || to < 0 || from >= nodes.Count || to >= nodes.Count) return false;

        List<List<int>> adj = Adjacency();
        float[] dist = new float[nodes.Count];
        int[] prev = new int[nodes.Count];
        bool[] done = new bool[nodes.Count];
        for (int i = 0; i < nodes.Count; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
        dist[from] = 0f;

        for (int step = 0; step < nodes.Count; step++)
        {
            int u = -1;
            for (int i = 0; i < nodes.Count; i++)
                if (!done[i] && dist[i] < float.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
            if (u < 0 || u == to) break;
            done[u] = true;

            foreach (int e in adj[u])
            {
                WalkEdge edge = edges[e];
                int v = edge.a == u ? edge.b : edge.a;
                if (done[v]) continue;
                // 펍 정문 길은 정문이 목적지일 때만 지난다 (지름길로 쓰지 않는다)
                if (edge.kind == WalkEdgeKind.DoorPath && v != to && u != from) continue;
                float cost = edge.length * (edge.kind == WalkEdgeKind.Crosswalk ? 1.3f : 1f);
                if (dist[u] + cost < dist[v])
                {
                    dist[v] = dist[u] + cost;
                    prev[v] = u;
                }
            }
        }

        if (dist[to] == float.MaxValue) return false;
        for (int n = to; n >= 0; n = prev[n]) route.Add(n);
        route.Reverse();
        return route[0] == from;
    }

    /// <summary>
    /// 횡단보도 선들을 교통 관리(차들이 보는 곳)에 등록한다. 행인은 선의 crosswalk 번호로 건너겠다고 알리고(Claim),
    /// 차는 알림이 있는 횡단보도 앞에서 선다. 같은 교통 관리에는 한 번만 등록한다.
    /// </summary>
    public void RegisterCrosswalks(RoadTraffic traffic)
    {
        if (traffic == null || registeredTraffic == traffic) return;
        registeredTraffic = traffic;
        foreach (WalkEdge edge in edges)
            edge.crosswalk = edge.kind == WalkEdgeKind.Crosswalk
                ? traffic.AddCrosswalk(nodes[edge.a].position, nodes[edge.b].position, crosswalkHalfWidth)
                : -1;
    }
}
