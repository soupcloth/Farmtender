using System.Collections.Generic;

/// <summary>
/// 도로 지도에서 목적지까지 거쳐 갈 차선들을 찾는다 (가장 짧은 길).
/// </summary>
public static class RoadRoutePlanner
{
    /// <summary>좌회전은 마주 오는 차를 기다려야 하므로, 같은 거리라면 덜 고르도록 얹는 비용.</summary>
    public const float LeftTurnPenalty = 3f;

    /// <summary>
    /// startNode에서 goalNode까지 가는 차선들을 순서대로 route에 담는다. 길이 없으면 false.
    /// </summary>
    public static bool FindRoute(RoadGraph graph, int startNode, int goalNode, List<int> route)
    {
        route.Clear();
        int count = graph.nodes.Count;
        if (startNode < 0 || startNode >= count || goalNode < 0 || goalNode >= count) return false;

        float[] cost = new float[count];
        int[] viaLane = new int[count]; // 이 지점에 도착할 때 탄 차선
        bool[] done = new bool[count];
        for (int i = 0; i < count; i++)
        {
            cost[i] = float.PositiveInfinity;
            viaLane[i] = -1;
        }
        cost[startNode] = 0f;

        // 지점 수가 적으므로(수십~수백 개) 단순한 방식으로 충분하다
        while (true)
        {
            int current = -1;
            for (int i = 0; i < count; i++)
                if (!done[i] && cost[i] < float.PositiveInfinity && (current < 0 || cost[i] < cost[current])) current = i;

            if (current < 0) return false; // 갈 수 있는 곳을 다 봤는데 목적지가 없다
            if (current == goalNode) break;
            done[current] = true;

            foreach (int laneIndex in graph.OutgoingLanes(current))
            {
                RoadLane lane = graph.lanes[laneIndex];
                float next = cost[current] + lane.length + (lane.turn == RoadTurn.Left ? LeftTurnPenalty : 0f);
                if (next < cost[lane.to])
                {
                    cost[lane.to] = next;
                    viaLane[lane.to] = laneIndex;
                }
            }
        }

        // 목적지에서 거꾸로 따라가며 차선을 모은다
        for (int node = goalNode; node != startNode;)
        {
            int laneIndex = viaLane[node];
            if (laneIndex < 0) { route.Clear(); return false; }
            route.Add(laneIndex);
            node = graph.lanes[laneIndex].from;
        }
        route.Reverse();
        return route.Count > 0;
    }
}
