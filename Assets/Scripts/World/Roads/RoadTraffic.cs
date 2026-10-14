using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도로 위의 차들이 서로를 알 수 있게 해 주는 교통 관리: 누가 내 앞에 있는지, 교차로에 지금 들어가도 되는지를 답한다.
/// 물리 충돌 검사가 아니라 "어느 차선의 어디쯤에 있는지"로 판단하므로 가볍고, 게임 밖에서도 그대로 돌려 볼 수 있다.
/// 교차로는 모두 정지 후 출발(먼저 온 차가 먼저) 방식이고, 길이 겹치지 않는 차들은 동시에 지나간다.
/// </summary>
public class RoadTraffic
{
    private class Waiting
    {
        public RoadDriver driver;
        public int connector;    // 지나가려는 교차로 안의 길
        public int arrival;      // 정지선에 선 순서
        public bool exitBlocked; // 건너편에 들어갈 자리가 없어서 못 가는 중인지
    }

    private class Occupant
    {
        public RoadDriver driver;
        public int connector;
        public int routeIndex; // 그 길이 운전자의 경로에서 몇 번째인지 (다 빠져나갔는지 확인하는 데 쓴다)
    }

    private readonly RoadGraph graph;
    private readonly List<RoadDriver> drivers = new List<RoadDriver>();
    private readonly Dictionary<int, List<Waiting>> waiting = new Dictionary<int, List<Waiting>>();
    private readonly Dictionary<int, List<Occupant>> occupants = new Dictionary<int, List<Occupant>>();
    private readonly Dictionary<long, bool> conflictCache = new Dictionary<long, bool>();
    private int arrivalCounter;

    /// <summary>두 길의 중심선이 이 거리보다 가까우면 서로 부딪히는 길로 본다 (차 폭 + 여유).</summary>
    public float conflictDistance = 1.9f;
    /// <summary>교차로 건너편 차선의 시작 부분에 이만큼 빈자리가 있어야 들어간다 (차 길이 + 간격).</summary>
    public float exitSpaceNeeded = 4f;

    public IReadOnlyList<RoadDriver> Drivers => drivers;

    public RoadTraffic(RoadGraph roadGraph)
    {
        graph = roadGraph;
    }

    public void Register(RoadDriver driver)
    {
        if (!drivers.Contains(driver)) drivers.Add(driver);
    }

    public void Unregister(RoadDriver driver)
    {
        drivers.Remove(driver);
        LeaveIntersections(driver);
    }

    /// <summary>교차로에 들어가겠다고 요청해 둔 것을 물린다 (아직 들어가지 않은 차가 당분간 들어갈 생각이 없을 때).</summary>
    public void WithdrawRequest(RoadDriver driver)
    {
        foreach (List<Waiting> list in waiting.Values) list.RemoveAll(w => w.driver == driver);
    }

    /// <summary>이 차가 기다리거나 차지하고 있던 교차로 자리를 모두 비운다 (차선을 벗어나거나 경로가 바뀔 때 부른다).</summary>
    public void LeaveIntersections(RoadDriver driver)
    {
        foreach (List<Waiting> list in waiting.Values) list.RemoveAll(w => w.driver == driver);
        foreach (List<Occupant> list in occupants.Values) list.RemoveAll(o => o.driver == driver);
    }

    /// <summary>
    /// 내 경로 위에서 가장 가까운 앞차를 찾는다. gap = 내 앞 범퍼에서 그 차의 뒤 범퍼까지의 거리.
    /// lookAhead 안에 앞차가 없으면 false.
    /// </summary>
    public bool FindLead(RoadDriver me, float lookAhead, out float gap, out float leadSpeed)
    {
        gap = float.PositiveInfinity;
        leadSpeed = 0f;
        IReadOnlyList<int> route = me.Route;
        float myFront = me.LaneDistance + me.FrontFromAxle;

        foreach (RoadDriver other in drivers)
        {
            if (other == me || other.Finished || other.OffGraph) continue;

            // 그 차가 있는 차선이 내 경로의 앞쪽에 있는지 (지금 차선부터 lookAhead 거리 안까지)
            float offset = 0f;
            for (int i = me.RouteIndex; i < route.Count; i++)
            {
                if (offset - myFront > lookAhead) break;
                if (route[i] == other.CurrentLane)
                {
                    float otherAxle = offset + other.LaneDistance;
                    // 같은 차선에서 나보다 뒤에 있는 차는 앞차가 아니다 (완전히 같은 자리면 먼저 만들어진 차를 앞차로 친다)
                    bool ahead = i > me.RouteIndex || otherAxle > me.LaneDistance
                        || (Mathf.Approximately(otherAxle, me.LaneDistance) && other.Id < me.Id);
                    if (ahead)
                    {
                        float distance = otherAxle - other.RearOverhang - myFront;
                        if (distance < gap)
                        {
                            gap = distance;
                            leadSpeed = other.Speed;
                        }
                    }
                    break;
                }
                offset += graph.lanes[route[i]].length;

                // 이 차선의 끝(갈림목)에서 다른 길로 막 들어선 차: 꼬리가 아직 갈림목에 걸쳐 있으면 내 앞을 막고 있는 것이다
                // (예: 교차로에 들어서자마자 멈춘 차의 뒤 범퍼가 정지선 위에 남아 있는 경우)
                if (graph.lanes[other.CurrentLane].from == graph.lanes[route[i]].to
                    && (i + 1 >= route.Count || route[i + 1] != other.CurrentLane)
                    && other.LaneDistance < other.RearOverhang + 0.5f)
                {
                    float distance = offset + other.LaneDistance - other.RearOverhang - myFront;
                    if (distance < gap)
                    {
                        gap = distance;
                        leadSpeed = other.Speed;
                    }
                    break;
                }
            }
        }
        return gap <= lookAhead;
    }

    /// <summary>
    /// 이 차선의 시작 부분(needed 거리)에 서 있거나 느리게 가는 차가 없는지. 교차로 건너편 자리 확인과 차 생성에 쓴다.
    /// </summary>
    public bool IsLaneStartClear(int lane, float needed, RoadDriver ignore, bool evenIfMoving = false)
    {
        if (lane < 0) return true;
        foreach (RoadDriver other in drivers)
        {
            if (other == ignore || other.Finished || other.OffGraph || other.CurrentLane != lane) continue;
            // 빠르게 지나가는 차는 곧 자리를 비우므로 막힌 것으로 보지 않는다 (evenIfMoving이면 그런 차도 막힌 것으로 본다)
            if (other.LaneDistance - other.RearOverhang < needed && (evenIfMoving || other.Speed < 1.5f)) return false;
        }
        return true;
    }

    /// <summary>
    /// 차선 위의 한 자리(station)에 끼어들거나 가로질러도 되는지: 그 자리 근처에 차가 없고, 다가오는 차도 없어야 한다.
    /// approach = 다가오는 차를 살피는 거리 (그 자리를 지나는 데 오래 걸릴수록 멀리 봐야 한다).
    /// </summary>
    public bool IsStationClear(RoadDriver me, int lane, float station, float approach)
    {
        foreach (RoadDriver other in drivers)
        {
            if (other == me || other.Finished || other.OffGraph) continue;

            // 그 차의 경로가 이 자리를 지나는지, 지난다면 앞 범퍼에서 얼마나 남았는지
            IReadOnlyList<int> route = other.Route;
            float toGo = -(other.LaneDistance + other.FrontFromAxle);
            bool passes = false;
            for (int i = other.RouteIndex; i < route.Count && i <= other.RouteIndex + 3; i++)
            {
                if (route[i] == lane)
                {
                    toGo += station;
                    passes = true;
                    break;
                }
                toGo += graph.lanes[route[i]].length;
            }
            if (!passes) continue;

            if (toGo > -6f && toGo < 5f) return false; // 그 자리 근처에 있다
            bool committed = graph.lanes[other.CurrentLane].kind == RoadLaneKind.Connector; // 교차로 안에 이미 들어섰다
            RoadLane otherLane = graph.lanes[other.CurrentLane];
            bool atStopLine = graph.nodes[otherLane.to].kind == RoadNodeKind.StopLine
                && otherLane.length - other.LaneDistance - other.FrontFromAxle < 1.5f; // 정지선 맨 앞에 섰거나 막 서려는 차: 곧 출발할 수 있다
            if (toGo >= 5f && toGo < approach && (other.Speed > 0.5f || committed || atStopLine)) return false;
        }
        return true;
    }

    /// <summary>
    /// 정지선에 선 차가 교차로에 들어가도 되는지 묻는다. 들어가도 되면 true (그때부터 빠져나갈 때까지 그 길을 차지한다).
    /// 들어갈 수 있는 조건: 건너편에 내 차가 들어갈 자리가 있고, 교차로 안의 차들과 길이 겹치지 않고,
    /// 나보다 먼저 와서 기다리는 차들 중 길이 겹치는 차가 없어야 한다.
    /// connectorRouteIndex = 그 길이 내 경로에서 몇 번째인지, exitLane = 교차로를 지나 들어설 차선(없으면 -1).
    /// exitBlocked = 못 들어가는 까닭이 건너편에 자리가 없어서인지.
    /// </summary>
    public bool TryEnter(RoadDriver me, int intersection, int connector, int connectorRouteIndex, int exitLane, out bool exitBlocked)
    {
        exitBlocked = false;
        List<Waiting> queue = GetList(waiting, intersection);
        List<Occupant> inside = GetList(occupants, intersection);

        // 교차로를 다 빠져나간 차는 내보낸다
        inside.RemoveAll(o => o.driver.Finished || o.driver.OffGraph || o.driver.RouteIndex > o.routeIndex + 1
            || (o.driver.RouteIndex == o.routeIndex + 1 && o.driver.LaneDistance - o.driver.RearOverhang > 0.5f));

        Waiting mine = queue.Find(w => w.driver == me);
        if (mine == null)
        {
            mine = new Waiting { driver = me, arrival = arrivalCounter++ };
            queue.Add(mine);
        }
        mine.connector = connector;

        // 건너편이 막혀 있으면 교차로 한가운데에 서게 되므로 들어가지 않는다
        mine.exitBlocked = !IsLaneStartClear(exitLane, exitSpaceNeeded, me);
        exitBlocked = mine.exitBlocked;
        if (mine.exitBlocked) return false;

        foreach (Occupant occupant in inside)
            if (Conflicts(occupant.connector, connector)) return false;

        // 먼저 온 차에게 양보한다. 단, 건너편이 막혀서 어차피 못 가는 차는 기다려 주지 않는다
        foreach (Waiting other in queue)
        {
            if (other == mine || other.exitBlocked || other.arrival > mine.arrival) continue;
            if (Conflicts(other.connector, connector)) return false;
        }

        queue.Remove(mine);
        inside.Add(new Occupant { driver = me, connector = connector, routeIndex = connectorRouteIndex });
        return true;
    }

    private static List<T> GetList<T>(Dictionary<int, List<T>> map, int key)
    {
        List<T> list;
        if (!map.TryGetValue(key, out list))
        {
            list = new List<T>();
            map[key] = list;
        }
        return list;
    }

    /// <summary>교차로 안의 두 길이 서로 부딪히는지 (같은 길, 같은 정지선에서 출발하는 길, 가까이 지나거나 만나는 길).</summary>
    public bool Conflicts(int laneA, int laneB)
    {
        if (laneA == laneB) return true;
        RoadLane a = graph.lanes[laneA], b = graph.lanes[laneB];
        if (a.from == b.from || a.to == b.to) return true;

        long key = laneA < laneB ? ((long)laneA << 32) | (uint)laneB : ((long)laneB << 32) | (uint)laneA;
        bool result;
        if (conflictCache.TryGetValue(key, out result)) return result;

        result = false;
        for (int i = 1; i < a.points.Count && !result; i++)
            for (int k = 1; k < b.points.Count && !result; k++)
                result = SegmentDistance(a.points[i - 1], a.points[i], b.points[k - 1], b.points[k]) < conflictDistance;

        conflictCache[key] = result;
        return result;
    }

    // 두 선분 사이의 가장 가까운 거리 (서로 가로지르면 0)
    private static float SegmentDistance(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
    {
        float d1 = Cross(p2 - p1, q1 - p1), d2 = Cross(p2 - p1, q2 - p1);
        float d3 = Cross(q2 - q1, p1 - q1), d4 = Cross(q2 - q1, p2 - q1);
        if (d1 * d2 < 0f && d3 * d4 < 0f) return 0f;

        return Mathf.Min(Mathf.Min(PointSegment(p1, q1, q2), PointSegment(p2, q1, q2)),
                         Mathf.Min(PointSegment(q1, p1, p2), PointSegment(q2, p1, p2)));
    }

    private static float PointSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSqr = ab.sqrMagnitude;
        float t = lengthSqr > 0.000001f ? Mathf.Clamp(Vector2.Dot(p - a, ab) / lengthSqr, 0f, 1f) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
}
