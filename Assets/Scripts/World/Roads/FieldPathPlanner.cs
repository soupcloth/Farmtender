using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도로 밖(밭, 잔디, 건물 사이)에서 한 자리에서 다른 자리까지, 장애물을 피해 가는 길을 찾는다.
/// 주변을 1칸 단위로 나눠 비어 있는 칸만 이어 가장 짧은 길을 찾은 뒤, 곧장 갈 수 있는 구간은 곧게 편다.
/// 칸이 비어 있는지는 호출하는 쪽이 알려 준다 (게임에서는 물리 검사).
/// </summary>
public static class FieldPathPlanner
{
    private class Node
    {
        public Vector2Int cell;
        public Node parent;
        public float cost;     // 출발점에서 여기까지의 거리
        public float estimate; // cost + 목적지까지의 직선 거리
        public bool closed;
    }

    private static readonly Vector2Int[] Neighbors =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    private static Vector2Int CellOf(Vector2 p) => new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
    private static Vector2 CenterOf(Vector2Int c) => new Vector2(c.x + 0.5f, c.y + 0.5f);

    /// <summary>
    /// start에서 goal까지의 길을 path에 담는다 (start는 넣지 않고, 마지막 점은 goal). 못 찾으면 false.
    /// isFree(자리) = 그 자리에 차가 설 수 있는지. halfExtent = 살필 범위(출발점 기준 ±칸), maxNodes = 살필 칸 수의 한도.
    /// </summary>
    public static bool FindPath(Func<Vector2, bool> isFree, Vector2 start, Vector2 goal, List<Vector2> path,
        float halfExtent = 60f, int maxNodes = 6000)
    {
        path.Clear();
        Vector2Int startCell = CellOf(start), goalCell = CellOf(goal);
        Dictionary<Vector2Int, Node> nodes = new Dictionary<Vector2Int, Node>();
        Dictionary<Vector2Int, bool> free = new Dictionary<Vector2Int, bool>();
        List<Node> open = new List<Node>();

        Node first = new Node { cell = startCell, cost = 0f, estimate = Vector2.Distance(start, goal) };
        nodes[startCell] = first;
        open.Add(first);

        Node reached = null;
        while (open.Count > 0 && nodes.Count < maxNodes)
        {
            // 가장 유망한 칸을 꺼낸다 (칸 수가 많지 않아 단순한 방식으로 충분하다)
            int best = 0;
            for (int i = 1; i < open.Count; i++)
                if (open[i].estimate < open[best].estimate) best = i;
            Node current = open[best];
            open.RemoveAt(best);
            current.closed = true;

            if (current.cell == goalCell)
            {
                reached = current;
                break;
            }

            foreach (Vector2Int step in Neighbors)
            {
                Vector2Int next = current.cell + step;
                Vector2 center = CenterOf(next);
                if (Mathf.Abs(center.x - start.x) > halfExtent || Mathf.Abs(center.y - start.y) > halfExtent) continue;

                bool ok;
                if (!free.TryGetValue(next, out ok))
                {
                    ok = next == goalCell || isFree(center); // 목적지 칸은 도착할 자리이므로 따로 확인하지 않는다
                    free[next] = ok;
                }
                if (!ok) continue;

                float cost = current.cost + (step.x != 0 && step.y != 0 ? 1.414f : 1f);
                Node node;
                if (nodes.TryGetValue(next, out node))
                {
                    if (node.closed || cost >= node.cost) continue;
                }
                else
                {
                    node = new Node { cell = next };
                    nodes[next] = node;
                    open.Add(node);
                }
                node.parent = current;
                node.cost = cost;
                node.estimate = cost + Vector2.Distance(center, goal);
            }
        }
        if (reached == null) return false;

        // 칸 중심을 거꾸로 따라가 길을 만든다
        List<Vector2> raw = new List<Vector2>();
        for (Node n = reached; n != null && n.parent != null; n = n.parent) raw.Add(CenterOf(n.cell));
        raw.Reverse();
        if (raw.Count > 0) raw[raw.Count - 1] = goal;
        else raw.Add(goal);

        // 곧장 갈 수 있으면 중간 점을 건너뛴다 (칸을 따라 지그재그로 가지 않도록)
        Vector2 anchor = start;
        int index = 0;
        while (index < raw.Count)
        {
            int far = index;
            for (int j = Mathf.Min(raw.Count - 1, index + 12); j > index; j--)
            {
                if (IsLineFree(isFree, anchor, raw[j]))
                {
                    far = j;
                    break;
                }
            }
            path.Add(raw[far]);
            anchor = raw[far];
            index = far + 1;
        }
        return true;
    }

    private static bool IsLineFree(Func<Vector2, bool> isFree, Vector2 from, Vector2 to)
    {
        float length = Vector2.Distance(from, to);
        int steps = Mathf.Max(1, Mathf.CeilToInt(length / 0.5f));
        for (int i = 1; i < steps; i++)
            if (!isFree(Vector2.Lerp(from, to, i / (float)steps))) return false;
        return true;
    }
}
