using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도로에서 멀리 떨어진 곳에 서 있는 차(예: 플레이어가 밭에 몰고 가서 내린 차)를 도로로 돌려보낸다.
/// 원래 가려던 목적지로 갈 수 있는 차선 중 가기 좋은 곳을 고르고, 장애물을 피해 거기까지의 길을 찾아 따라간 뒤,
/// 오는 차가 없을 때 차선에 올라서서 원래 목적지로 간다. 앞이 막혀 있으면 먼저 조금 물러난다.
/// </summary>
public class RoadReturn
{
    public enum Phase { BackingUp, Driving, Done, Failed }

    public Phase State { get; private set; }

    /// <summary>도로까지 가는 동안의 속도.</summary>
    public float speed = 3f;

    private const float ClearSize = 2.6f;   // 길을 낼 때 필요한 빈 공간의 한 변 (차가 어느 방향으로 돌아도 들어가는 크기)
    private const float LeadOut = 2.5f;     // 출발할 때 차가 보고 있는 방향으로 먼저 나아가는 거리
    private const float JoinRun = 4f;       // 차선에 닿은 뒤 차선을 따라 나란히 가는 거리 (이만큼 간 뒤 차선 주행으로 넘어간다)
    private const float TurnRadius = 2.2f;

    private readonly RoadDriver driver;
    private readonly RoadGraph graph;
    private readonly IRoadSensor sensor;
    private readonly int goalNode;
    private readonly List<int> joinRoute = new List<int>();
    private bool backedUp;
    private bool setHold;

    /// <summary>goalNode = 원래 가려던 목적지(나가는 곳). 갈 수 없으면 다른 출구로 간다.</summary>
    public RoadReturn(RoadDriver roadDriver, RoadGraph roadGraph, IRoadSensor roadSensor, int goal)
    {
        driver = roadDriver;
        graph = roadGraph;
        sensor = roadSensor;
        goalNode = goal;
        State = Phase.Failed;
    }

    private bool IsFree(Vector2 point)
    {
        // 교차로 안으로는 길을 내지 않는다 (가로질러 가다가 한가운데에 서면 교차로 전체가 막힌다)
        foreach (RoadIntersection intersection in graph.intersections)
        {
            float reach = intersection.stopDistance + 1.3f;
            if (Mathf.Abs(point.x - intersection.center.x) < reach && Mathf.Abs(point.y - intersection.center.y) < reach) return false;
        }
        return sensor == null || sensor.IsAreaFree(driver, point, ClearSize);
    }

    /// <summary>길을 찾아 출발한다. 길이 없으면 false (차는 그 자리에 그대로 있다).</summary>
    public bool Begin()
    {
        Vector2 rear = driver.RearAxle, forward = driver.Forward;
        Vector2 lead = rear + forward * LeadOut;

        // 앞이 막혀 있으면(벽을 보고 서 있는 경우) 먼저 조금 물러나서 돌 공간을 만든다
        bool aheadFree = IsFree(lead) && IsFree(rear + forward * (LeadOut + 1.2f));
        if (!aheadFree)
        {
            if (backedUp || !IsFree(rear - forward * 1.5f) || !IsFree(rear - forward * 3f)) return Fail();

            backedUp = true;
            driver.ReleaseFromPlayer();
            driver.BeginManeuver(new List<Vector2> { rear, rear - forward * 3f }, true, 1.5f, true);
            State = Phase.BackingUp;
            return true;
        }

        // 갈 차선 후보: 차선마다 가장 가까운 자리를 구하고, (거기까지의 거리 + 거기서 목적지까지의 거리)가 작은 순으로 시도한다
        List<Candidate> candidates = new List<Candidate>();
        List<int> rest = new List<int>();
        for (int i = 0; i < graph.lanes.Count; i++)
        {
            RoadLane lane = graph.lanes[i];
            if (lane.kind != RoadLaneKind.Road || lane.length < JoinRun + 8f) continue;

            float station, lateral;
            graph.Project(i, lead, out station, out lateral);
            station = Mathf.Clamp(station, 4f, lane.length - JoinRun - 6f); // 교차로 바로 앞뒤에는 올라서지 않는다

            Candidate candidate = new Candidate { lane = i, station = station, point = graph.PointAt(i, station) };
            candidate.route.Add(i);
            float routeLength = lane.length - station;
            bool toGoal = lane.to == goalNode;
            if (!toGoal && RoadRoutePlanner.FindRoute(graph, lane.to, goalNode, rest))
            {
                toGoal = true;
                candidate.route.AddRange(rest);
                foreach (int k in rest) routeLength += graph.lanes[k].length;
            }
            if (!toGoal && graph.nodes[lane.to].kind != RoadNodeKind.Exit)
            {
                // 원래 목적지로는 못 가는 차선: 거기서 갈 수 있는 아무 출구로나 간다 (다른 후보가 없을 때만 쓰도록 점수를 나쁘게 준다)
                bool any = false;
                foreach (int exit in graph.NodesOfKind(RoadNodeKind.Exit))
                {
                    if (!RoadRoutePlanner.FindRoute(graph, lane.to, exit, rest)) continue;
                    candidate.route.AddRange(rest);
                    any = true;
                    break;
                }
                if (!any) continue;
            }
            candidate.score = Vector2.Distance(lead, candidate.point) * 1.5f + routeLength + (toGoal ? 0f : 500f);
            candidates.Add(candidate);
        }
        candidates.Sort((a, b) => a.score.CompareTo(b.score));

        // 점수가 좋은 후보 몇 개에 대해 실제로 길을 찾아 보고, (도로 밖을 가는 거리 + 도로로 가는 거리)가 가장 짧은 것을 고른다.
        // 도로 밖 거리에 더 큰 무게를 둔다: 밭을 길게 가로지르기보다 가까운 도로로 나가서 도로로 가는 편이 낫다
        List<Vector2> field = new List<Vector2>(), bestField = null;
        Candidate chosen = null;
        float bestTotal = float.PositiveInfinity;
        for (int c = 0; c < candidates.Count && c < 4; c++)
        {
            Candidate candidate = candidates[c];
            if (!FieldPathPlanner.FindPath(IsFree, lead, candidate.point, field)) continue;

            float offRoad = 0f;
            Vector2 previous = lead;
            foreach (Vector2 point in field)
            {
                offRoad += Vector2.Distance(previous, point);
                previous = point;
            }
            float total = offRoad * 2f + (candidate.score - Vector2.Distance(lead, candidate.point) * 1.5f);
            if (total >= bestTotal) continue;

            bestTotal = total;
            chosen = candidate;
            bestField = new List<Vector2>(field);
        }
        if (chosen == null) return Fail();

        // 길: 지금 자리 → 보는 방향으로 조금 → 찾은 길 → 차선 위 → 차선을 따라 나란히
        List<Vector2> corners = new List<Vector2> { rear, lead };
        corners.AddRange(bestField);
        corners.Add(graph.PointAt(chosen.lane, chosen.station + JoinRun));

        joinRoute.Clear();
        joinRoute.AddRange(chosen.route);
        driver.ReleaseFromPlayer();
        driver.BeginManeuver(PubVisit.RoundCorners(corners, TurnRadius), false, speed, false);
        State = Phase.Driving;
        return true;
    }

    private class Candidate
    {
        public int lane;
        public float station;
        public Vector2 point;
        public float score;
        public readonly List<int> route = new List<int>();
    }

    private bool Fail()
    {
        State = Phase.Failed;
        return false;
    }

    /// <summary>매 물리 프레임, 운전자의 Step보다 먼저 부른다.</summary>
    public void Step(float dt)
    {
        if (State == Phase.BackingUp)
        {
            if (driver.ManeuverDone && !Begin()) State = Phase.Failed; // 물러난 뒤 다시 길을 찾는다
            return;
        }
        if (State != Phase.Driving) return;

        if (driver.ManeuverDone)
        {
            // 차선 위에 나란히 올라섰다: 여기서부터 차선 주행으로 원래 목적지까지 간다
            if (setHold) driver.Hold = false;
            float station, lateral;
            graph.Project(joinRoute[0], driver.RearAxle, out station, out lateral);
            driver.JoinLane(joinRoute, station);
            State = Phase.Done;
            return;
        }

        // 곧 올라서거나 가로지를 차선에 오는 차가 있으면, 앞 범퍼가 그 차선에 들어서기 전에 서서 기다린다.
        // 범퍼가 이미 차선 안에 들어섰으면 서지 않고 끝까지 간다 (차선 위에 걸쳐 서면 오는 차와 서로 막게 된다)
        Vector2 bumper = driver.Position + driver.Forward * (driver.FrontFromAxle - driver.RearAxleOffset);
        bool hold = false;
        for (float ahead = driver.FrontFromAxle + 0.4f; ahead <= driver.FrontFromAxle + 6f && !hold; ahead += 0.8f)
        {
            Vector2 point = driver.ManeuverPointAhead(ahead);
            int lane;
            float station, lateral;
            if (!graph.TryFindNearestLane(point, Vector2.zero, 1.5f, out lane, out station, out lateral)) continue;

            int here;
            float hereStation, hereLateral;
            bool alreadyIn = graph.TryFindNearestLane(bumper, Vector2.zero, 1.5f, out here, out hereStation, out hereLateral) && here == lane;
            if (!alreadyIn && !graph.Traffic.IsStationClear(driver, lane, station, 22f)) hold = true;
        }
        if (hold || setHold) driver.Hold = hold;
        setHold = hold;
    }

    /// <summary>그만둔다 (차가 사라지거나 플레이어가 다시 탈 때).</summary>
    public void Cancel()
    {
        if (setHold) driver.Hold = false;
        setHold = false;
        State = Phase.Failed;
    }
}
