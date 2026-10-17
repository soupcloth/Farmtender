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
        public bool crosswalkHeld; // 횡단보도의 사람을 기다리느라 아직 못 가는 중인지 (순서는 지키되 다른 차를 막지 않는다)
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
    public float conflictDistance = 2.4f;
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

    /// <summary>
    /// 정지선에서 횡단보도의 사람을 기다리는 중: 교차로 순서(먼저 온 차)는 지키되, 그동안 다른 차들은 이 차를 기다리지 않는다.
    /// 사람이 다 건너면 이 차가 다시 차례를 요청하고, 그때는 먼저 온 순서대로 들어간다.
    /// </summary>
    public void HoldForCrosswalk(RoadDriver me, int intersection, int connector)
    {
        List<Waiting> queue = GetList(waiting, intersection);
        Waiting mine = queue.Find(w => w.driver == me);
        if (mine == null)
        {
            mine = new Waiting { driver = me, arrival = arrivalCounter++ };
            queue.Add(mine);
        }
        mine.connector = connector;
        mine.crosswalkHeld = true;
    }

    /// <summary>
    /// 이 차가 횡단보도 차례를 쓸 수 있는 자리에 있는지: 교차로 앞에서 가장 먼저 온 차(건너편이 막혀 못 가는 차는 빼고)이거나,
    /// 이미 교차로 안에 들어간 차이거나, 교차로 순서를 아직 요청하지 않았지만 자기 차선 맨 앞에 선 차(정지선에 닿기 전에 횡단보도 앞에서 선 차).
    /// 여러 차가 저마다 다른 횡단보도의 차례를 쥐고 서로 상대의 횡단보도를 막지 않게 한다.
    /// </summary>
    public bool MayUseCrosswalkTurn(RoadDriver me)
    {
        foreach (List<Waiting> queue in waiting.Values)
        {
            Waiting mine = queue.Find(w => w.driver == me);
            if (mine == null) continue;
            if (mine.exitBlocked) return false;
            foreach (Waiting other in queue)
                if (other != mine && !other.exitBlocked && other.arrival < mine.arrival) return false;
            return true;
        }
        foreach (List<Occupant> inside in occupants.Values)
            if (inside.Exists(o => o.driver == me)) return true;
        // 아직 교차로 순서를 요청하지 않았다: 자기 차선 맨 앞(바로 앞에 차가 없음)일 때만
        float gap, leadSpeed;
        return !FindLead(me, 8f, out gap, out leadSpeed);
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
        mine.crosswalkHeld = false;

        // 건너편이 막혀 있으면 교차로 한가운데에 서게 되므로 들어가지 않는다
        mine.exitBlocked = !IsLaneStartClear(exitLane, exitSpaceNeeded, me);
        exitBlocked = mine.exitBlocked;
        if (mine.exitBlocked) return false;

        foreach (Occupant occupant in inside)
            if (Conflicts(occupant.connector, connector)) return false;

        // 먼저 온 차에게 양보한다. 단, 건너편이 막혀서 어차피 못 가는 차는 기다려 주지 않는다
        foreach (Waiting other in queue)
        {
            if (other == mine || other.exitBlocked || other.crosswalkHeld || other.arrival > mine.arrival) continue;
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

    // ── 횡단보도: 언제나 사람이 우선 ──
    // 사람(행인)은 횡단보도에 다가가면 그 횡단보도를 "건너겠다"고 알리고(Claim), 다 건너면 거둔다(Release).
    // 차는 알림이 있는 횡단보도 앞에서 선다. 사람은 차가 몸으로 횡단보도를 막고 있거나, 너무 가까워 설 수 없는 차가 있을 때만 기다린다.
    // 차가 사람 때문에 횡단보도 위에 서는 일이 없으므로, 사람과 차가 서로를 기다리며 멈추는 일이 생기지 않는다.
    // 사람이 끊임없이 오면 차가 영영 못 가므로, 횡단보도 앞에서 오래 기다린 차에게는 차례를 준다 (RoadDriver.HasCrosswalkTurn):
    // 그동안 아직 건너기 시작하지 않은 사람은 기다리고, 차는 이미 건너는 사람이 다 건너면 지나간다.

    /// <summary>횡단보도 하나: a에서 b로 차도를 건너는 줄과, 줄에서 양옆으로의 폭(halfWidth).</summary>
    public class Crosswalk
    {
        public Vector2 a, b;
        public float halfWidth;
        /// <summary>건너는 중이거나 건너려고 기다리는 사람 수.</summary>
        public int claims;
        /// <summary>그중 이미 건너기 시작한 사람 수.</summary>
        public int crossing;
    }

    private readonly List<Crosswalk> crosswalks = new List<Crosswalk>();
    public IReadOnlyList<Crosswalk> Crosswalks => crosswalks;

    /// <summary>횡단보도를 더하고 번호를 돌려준다.</summary>
    public int AddCrosswalk(Vector2 a, Vector2 b, float halfWidth)
    {
        crosswalks.Add(new Crosswalk { a = a, b = b, halfWidth = halfWidth });
        return crosswalks.Count - 1;
    }

    /// <summary>사람이 이 횡단보도를 건너려 한다 (차는 그 앞에서 선다).</summary>
    public void Claim(int id) { if (id >= 0 && id < crosswalks.Count) crosswalks[id].claims++; }

    /// <summary>알린 사람이 건너기 시작했다.</summary>
    public void Commit(int id) { if (id >= 0 && id < crosswalks.Count) crosswalks[id].crossing++; }

    /// <summary>다 건넜다 (또는 건너지 않기로 했다). committed = 건너기 시작했던 사람인지.</summary>
    public void Release(int id, bool committed)
    {
        if (id < 0 || id >= crosswalks.Count) return;
        Crosswalk c = crosswalks[id];
        c.claims = Mathf.Max(0, c.claims - 1);
        if (committed) c.crossing = Mathf.Max(0, c.crossing - 1);
    }

    /// <summary>
    /// 점이 횡단보도 안인지. lineMargin = 건너는 줄 방향(차도를 가로지르는 방향)으로 넓히는 거리,
    /// widthMargin = 폭 방향(차가 달리는 방향)으로 넓히는 거리.
    /// </summary>
    public static bool Inside(Crosswalk c, Vector2 p, float lineMargin, float widthMargin)
    {
        Vector2 along = c.b - c.a;
        float length = along.magnitude;
        if (length < 0.0001f) return false;
        along /= length;
        Vector2 rel = p - c.a;
        float u = Vector2.Dot(rel, along);
        float w = rel.x * along.y - rel.y * along.x;
        return u > -lineMargin && u < length + lineMargin && Mathf.Abs(w) < c.halfWidth + widthMargin;
    }

    /// <summary>
    /// 차 몸이 이 횡단보도 위에 걸쳐 있는지 (차 몸의 앞뒤를 따라 몇 군데를 본다). shrink만큼 폭을 좁혀 본다
    /// (사람은 가운데 줄 가까이로 걸으므로, 도는 차의 모서리가 횡단보도 가장자리를 스친 것은 길을 막은 것으로 보지 않는다).
    /// </summary>
    public static bool IsBodyOn(Crosswalk c, RoadDriver car, float shrink = 0f)
    {
        Vector2 forward = car.Forward, right = new Vector2(forward.y, -forward.x);
        Vector2 along = c.b - c.a;
        along /= Mathf.Max(0.0001f, along.magnitude);
        Vector2 across = new Vector2(along.y, -along.x);
        // 차 폭을 횡단보도의 두 방향으로 나눠 넓힌다 (차가 어느 쪽으로 서 있든 몸의 모서리까지 본다)
        float lineMargin = car.HalfWidth * Mathf.Abs(Vector2.Dot(right, along));
        float widthMargin = car.HalfWidth * Mathf.Abs(Vector2.Dot(right, across)) - shrink;
        for (int i = 0; i <= 4; i++)
        {
            Vector2 p = car.Position + forward * (car.HalfLength * (i / 2f - 1f));
            if (Inside(c, p, lineMargin, widthMargin)) return true;
        }
        return false;
    }

    /// <summary>
    /// 사람이 지금 건너기 시작해도 되는지: 차가 몸으로 횡단보도를 막고 있지 않고,
    /// 세게 밟아도 횡단보도 앞에 설 수 없을 만큼 가까이 달려오는 차가 없으면 건넌다 (그 밖의 차는 사람을 보고 선다).
    /// </summary>
    public bool CanStartCrossing(int id)
    {
        if (id < 0 || id >= crosswalks.Count) return true;
        Crosswalk c = crosswalks[id];
        foreach (RoadDriver car in drivers)
        {
            if (car.Finished || car.Parked) continue;
            if (car.HasCrosswalkTurn(c)) return false; // 오래 기다린 차의 차례
            // 횡단보도를 몸으로 막은 차는 비킬 때까지 기다린다. 단, 오래 서 있는 차(버려진 차 등)는 비켜 돌아서 건넌다
            bool parkedThere = car.Abandoned || car.StillTime > 3f;
            if (!parkedThere && IsBodyOn(c, car, 0.4f)) return false;

            float speed = Mathf.Abs(car.Speed);
            if (speed < 0.3f) continue;
            Vector2 heading = car.Speed >= 0f ? car.Forward : -car.Forward;
            float reach = speed * speed / (2f * Mathf.Max(0.1f, car.MaxBraking)) + 0.5f;
            Vector2 front = car.Position + heading * car.HalfLength;
            for (float t = 0f; t <= reach; t += 0.25f)
                if (Inside(c, front + heading * t, car.HalfWidth, 0f)) return false;
        }
        return true;
    }

    // ── 오른쪽으로 도는 차가 지나가는 자리 ──
    // 오른쪽으로 도는 차의 몸은 교차로 모퉁이의 도보 위로 조금 지나간다. 건너는 중이 아닌 사람이 그 자리에 서 있으면
    // 도는 차가 사람을 보고 횡단보도 위에서 서고, 사람은 그 차 때문에 못 건너 서로 기다리게 된다. 그래서 사람은 그 띠 밖에 선다.
    private List<List<Vector2>> rightTurnPaths;

    /// <summary>p가 오른쪽으로 도는 길(중심선)에서 clearance보다 가까우면 그만큼 떨어지도록 밀어낸 자리 (한 번에 maxStep까지).</summary>
    public Vector2 KeepOutOfTurns(Vector2 p, float clearance, float maxStep)
    {
        if (rightTurnPaths == null)
        {
            rightTurnPaths = new List<List<Vector2>>();
            foreach (RoadLane lane in graph.lanes)
                if (lane.kind == RoadLaneKind.Connector && lane.turn == RoadTurn.Right && lane.points.Count >= 2) rightTurnPaths.Add(lane.points);
        }
        foreach (List<Vector2> path in rightTurnPaths)
        {
            float best = float.MaxValue;
            Vector2 nearest = p;
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 a = path[i - 1], ab = path[i] - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 0.000001f ? Mathf.Clamp(Vector2.Dot(p - a, ab) / len2, 0f, 1f) : 0f;
                Vector2 q = a + ab * t;
                float d2 = (p - q).sqrMagnitude;
                if (d2 < best) { best = d2; nearest = q; }
            }
            float dist = Mathf.Sqrt(best);
            if (dist >= clearance || dist < 0.0001f) continue;
            p += (p - nearest) * (Mathf.Min(clearance - dist, maxStep) / dist);
        }
        return p;
    }

    // ── 차도 위인지 ──
    private List<List<Vector2>> roadPaths;

    /// <summary>
    /// p가 차도 위인지: 차선(교차로 안의 곧은 길·왼쪽으로 도는 길 포함) 중심선에서 1.3칸 안. 오른쪽으로 도는 길은 모퉁이 도보 위로
    /// 조금 지나가므로 넣지 않는다 (그 자리는 도보다). 차는 도로를 달리는 동안 도보에 선 사람 때문에 서지 않는다.
    /// </summary>
    public bool IsOnRoad(Vector2 p)
    {
        if (roadPaths == null)
        {
            roadPaths = new List<List<Vector2>>();
            foreach (RoadLane lane in graph.lanes)
                if (lane.points.Count >= 2 && (lane.kind == RoadLaneKind.Road || (lane.kind == RoadLaneKind.Connector && lane.turn != RoadTurn.Right)))
                    roadPaths.Add(lane.points);
        }
        const float HalfLane = 1.3f;
        foreach (List<Vector2> path in roadPaths)
        {
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 a = path[i - 1], ab = path[i] - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 0.000001f ? Mathf.Clamp(Vector2.Dot(p - a, ab) / len2, 0f, 1f) : 0f;
                if ((p - (a + ab * t)).sqrMagnitude < HalfLane * HalfLane) return true;
            }
        }
        return false;
    }
}
