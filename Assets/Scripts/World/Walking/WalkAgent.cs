using System.Collections.Generic;
using UnityEngine;

/// <summary>행인이 아닌 사람 하나 (플레이어, 거위, 차 손님): 행인은 이들을 보고 비켜 걷는다.</summary>
public struct WalkPerson
{
    public Vector2 position;
    public Vector2 velocity;
}

/// <summary>
/// 행인 한 명의 바깥 걷기 계산 (보행 지도 위). 물리·Transform을 쓰지 않는 순수 계산이라 Unity 없이 시뮬레이션으로 검증할 수 있다.
/// - 보행 지도의 길(점들)을 따라 진행 방향 오른쪽으로 비켜 걷는다.
/// - 횡단보도는 언제나 사람 우선: 2.5칸 앞에서 교통 관리에 건너겠다고 알리고(Claim), 건너기 시작하면 Commit, 다 건너면 Release.
///   차가 몸으로 횡단보도를 막고 있거나 너무 가까워 설 수 없을 때만 도로 가장자리에서 조금 물러난 자리에서 기다린다.
/// - 다른 사람을 비켜 걷고, 서 있는 사람 뒤에 줄을 서며, 너무 가까우면 앞뒤 가리지 않고 서로 밀어낸다.
/// - 차는 피해 가고 (멈춰 기다리지 않는다), 차와 겹치면 차 밖으로 밀려난다 (사람은 차를 밀지 못한다).
/// </summary>
public class WalkAgent
{
    public enum Wait { None, Car, Queue }

    // 다른 사람 피하기
    private const float AvoidRange = 1.6f;      // 이 거리 안의 사람만 본다
    private const float PersonalSpace = 0.75f;  // 옆으로 이만큼 떨어져 있으면 그냥 지나친다
    private const float MaxDodge = 0.6f;        // 도보에서 옆으로 비켜서는 최대 거리 (횡단보도에서는 절반)
    private const float DodgeRate = 1.6f;       // 옆으로 비켜서는 빠르기 (칸/초)
    private const float MinSeparation = 0.6f;   // 행인끼리 이보다 가까우면 서로 밀어낸다
    // 오른쪽으로 도는 길(중심선)에서 이만큼 떨어져 선다: 차 폭 절반(최대 0.85) + 차가 사람 옆에 두는 여유(0.1) + 사람 몸(0.32)과 조금 더
    private const float TurnClearance = 1.35f;
    /// <summary>사람 몸의 반지름 (차와 겹치는지 볼 때).</summary>
    public const float BodyRadius = 0.25f;
    // 횡단보도
    private const float ClaimDistance = 2.5f;   // 횡단보도 시작까지 이만큼 남으면 건너겠다고 알린다 (차가 미리 줄인다)
    private const float WaitBack = 1.1f;        // 기다릴 때는 횡단보도 시작(도로 가장자리)에서 이만큼 도보 쪽에 선다 (차 레이더에 걸리지 않게)

    public Vector2 Position;
    public Vector2 Heading = new Vector2(1f, 0f);
    public float CurrentSpeed;
    /// <summary>바깥 길을 걷는 중인지 (펍 안에 있는 동안은 false: 다른 행인이 보지 않는다).</summary>
    public bool Active = true;
    public Wait Waiting { get; private set; }
    public bool CrossingCommitted { get; private set; }
    public bool Finished => pointIndex >= points.Count;
    /// <summary>건너겠다고 알린 횡단보도 번호 (없으면 -1).</summary>
    public int ClaimedCrosswalk => claimedCrosswalk;

    private readonly WalkGraph graph;
    private readonly List<WalkAgent> crowd;
    private readonly float speed;
    private readonly float sideOffset;
    private readonly float tieBreak;
    private readonly List<Vector2> points = new List<Vector2>();
    private readonly List<WalkEdge> pointEdges = new List<WalkEdge>();
    private int pointIndex;
    private float dodge;
    private RoadTraffic claimedTraffic;
    // 사람 무리 속에서 서로 비키다가 아무도 못 나아가는 경우(제자리걸음): 2초 넘게 나아가지 못하면 잠깐(2.5초) 다른 사람을 지나쳐 걷는다
    private const float JamTime = 2f, PassThroughTime = 1.5f;
    private float bestRemaining = float.MaxValue; // 지금까지 가장 가까이 간 남은 거리
    private float progressTimer, passThrough;
    private int claimedCrosswalk = -1;
    private int claimedPoint = -1;

    public WalkAgent(WalkGraph walkGraph, List<WalkAgent> sharedCrowd, float walkSpeed, float rightOffset, float tieSide)
    {
        graph = walkGraph;
        crowd = sharedCrowd;
        speed = walkSpeed;
        sideOffset = rightOffset;
        tieBreak = tieSide >= 0f ? 1f : -1f;
        crowd.Add(this);
    }

    /// <summary>행인이 사라질 때: 알린 횡단보도를 거두고 무리에서 빠진다.</summary>
    public void Dispose()
    {
        ReleaseCrosswalk();
        crowd.Remove(this);
    }

    /// <summary>확인용: 지금 걷는 점, 목표, 다음 횡단보도와 그 시작점까지의 거리.</summary>
    public string DebugState()
    {
        if (Finished) return "finished";
        int cross = UpcomingCrosswalk();
        string c = cross >= 0 ? string.Format(" nextCross@{0} curb {1} toCurb {2:0.00}", cross, points[cross - 1 >= 0 ? cross - 1 : 0], cross > pointIndex ? PathDistance(Position, pointIndex, cross - 1) : 0f) : "";
        return string.Format("idx {0}/{1} target {2} edge {3}{4} claimed {5}@{6}", pointIndex, points.Count, points[pointIndex], pointEdges[pointIndex] != null ? pointEdges[pointIndex].kind.ToString() : "corner", c, claimedCrosswalk, claimedPoint);
    }

    /// <summary>첫 점(시작 자리).</summary>
    public Vector2 StartPoint => points.Count > 0 ? points[0] : Position;

    /// <summary>지도 위의 길(점 번호들)을 걸어갈 점들로 바꾼다. 선마다 진행 방향 오른쪽으로 sideOffset만큼 비켜 걷는다.</summary>
    public void SetRoute(List<int> route)
    {
        bestRemaining = float.MaxValue;
        progressTimer = 0f;
        points.Clear();
        pointEdges.Clear();
        pointIndex = 0;
        ReleaseCrosswalk();
        for (int i = 1; i < route.Count; i++)
        {
            Vector2 a = graph.nodes[route[i - 1]].position, b = graph.nodes[route[i]].position;
            WalkEdge edge = graph.EdgeBetween(route[i - 1], route[i]);
            Vector2 d = b - a;
            float len = d.magnitude;
            Vector2 dir = len > 0.0001f ? d / len : new Vector2(1f, 0f);
            float offset = edge != null && edge.kind == WalkEdgeKind.DoorPath ? 0f : sideOffset;
            Vector2 right = new Vector2(dir.y, -dir.x) * offset;
            points.Add(a + right);
            pointEdges.Add(null); // 선의 시작점으로 옮겨 가는 짧은 걸음 (모퉁이)
            points.Add(b + right);
            pointEdges.Add(edge);
        }
    }

    /// <summary>
    /// dt초만큼 걷는다. traffic = 차들과 횡단보도 (없으면 차를 보지 않는다), others = 행인이 아닌 사람들.
    /// </summary>
    public void Step(float dt, RoadTraffic traffic, List<WalkPerson> others)
    {
        if (Finished) { CurrentSpeed = 0f; return; }
        if (traffic != null) graph.RegisterCrosswalks(traffic);

        // 다 건넌 횡단보도의 알림을 거둔다
        if (claimedPoint >= 0 && pointIndex > claimedPoint) ReleaseCrosswalk();

        Waiting = Wait.None;
        float maxTravel = float.PositiveInfinity;
        float stepBack = 0f;
        int cross = UpcomingCrosswalk();
        if (cross >= 0)
        {
            WalkEdge edge = pointEdges[cross];
            if (cross == pointIndex)
            {
                // 이미 횡단보도 위: 멈추지 않고 건넌다
                Claim(traffic, edge, cross);
                Commit();
            }
            else if (!(CrossingCommitted && claimedPoint == cross))
            {
                float toCurb = PathDistance(Position, pointIndex, cross - 1);
                if (toCurb < ClaimDistance)
                {
                    Claim(traffic, edge, cross);
                    bool go = traffic == null || traffic.CanStartCrossing(edge.crosswalk);
                    if (go && toCurb < WaitBack + 0.05f) Commit();
                    else if (!go)
                    {
                        maxTravel = Mathf.Max(0f, toCurb - WaitBack);
                        if (maxTravel < 0.05f) Waiting = Wait.Car;
                        // 이미 대기 자리보다 도로 가까이 와 있으면 대기 자리까지 물러선다 (도로 가장자리에 서 있으면 차가 사람을 보고 선다)
                        if (toCurb < WaitBack - 0.05f) stepBack = Mathf.Min(speed * dt, WaitBack - toCurb);
                    }
                }
            }
        }

        if (stepBack > 0f)
        {
            // 걸어온 길을 따라 뒤로 (지금 구간의 반대 방향)
            Vector2 seg = pointIndex > 0 ? points[pointIndex] - points[pointIndex - 1] : Heading;
            float len = seg.magnitude;
            if (len > 0.01f) Position -= seg * (stepBack / len);
        }
        // 제자리걸음 확인: 걸으려는데(기다리는 중이 아님) 2초 동안 남은 거리가 0.3칸도 줄지 않았으면 잠깐 사람을 지나쳐 걷는다
        // (얼마나 움직였는지가 아니라 목적지에 가까워졌는지로 본다: 제자리에서 이리저리 밀리기만 하는 것도 잡는다)
        if (passThrough > 0f) passThrough -= dt;
        bool waiting = Waiting != Wait.None || !float.IsPositiveInfinity(maxTravel);
        if (waiting) passThrough = 0f; // 기다리는 동안은 다른 사람과 겹쳐 서지 않는다
        float remaining = PathDistance(Position, pointIndex, points.Count - 1);
        if (waiting || remaining < bestRemaining - 0.3f)
        {
            bestRemaining = remaining;
            progressTimer = 0f;
        }
        else if ((progressTimer += dt) > JamTime)
        {
            passThrough = PassThroughTime;
            progressTimer = 0f;
            bestRemaining = remaining;
        }

        Walk(dt, traffic, others, maxTravel);
    }

    /// <summary>제자리걸음에서 벗어나려고 잠깐 다른 사람을 지나쳐 걷는 중인지.</summary>
    public bool PassingThrough => passThrough > 0f;

    // 지금 걷는 점부터 몇 점 안에 있는 횡단보도 선의 끝 점 번호 (없으면 -1). 그 앞 점이 횡단보도 시작(도로 가장자리)이다
    private int UpcomingCrosswalk()
    {
        for (int j = pointIndex; j < pointEdges.Count && j <= pointIndex + 2; j++)
            if (pointEdges[j] != null && pointEdges[j].kind == WalkEdgeKind.Crosswalk) return j;
        return -1;
    }

    // 지금 자리에서 점들을 따라 target 점까지 걸어갈 거리. 첫 구간은 진행 방향으로 남은 거리만 친다
    // (옆으로 비켜서 있으면 곧은 거리는 실제로 앞으로 남은 거리보다 길어, 도로 가장자리 가까이 서 놓고도 멀리 있다고 착각한다)
    private float PathDistance(Vector2 position, int from, int target)
    {
        if (target < from) return 0f;
        float distance;
        Vector2 seg = from > 0 ? points[from] - points[from - 1] : Vector2.zero;
        float segLen = seg.magnitude;
        if (segLen > 0.01f) distance = Mathf.Max(0f, Vector2.Dot(points[from] - position, seg / segLen));
        else distance = Vector2.Distance(position, points[from]);
        for (int k = from + 1; k <= target; k++) distance += Vector2.Distance(points[k - 1], points[k]);
        return distance;
    }

    private void Claim(RoadTraffic traffic, WalkEdge edge, int crossPoint)
    {
        if (claimedPoint == crossPoint) return;
        ReleaseCrosswalk();
        claimedPoint = crossPoint;
        claimedCrosswalk = edge.crosswalk;
        claimedTraffic = traffic;
        if (traffic != null && claimedCrosswalk >= 0) traffic.Claim(claimedCrosswalk);
    }

    private void Commit()
    {
        if (CrossingCommitted) return;
        CrossingCommitted = true;
        if (claimedTraffic != null && claimedCrosswalk >= 0) claimedTraffic.Commit(claimedCrosswalk);
    }

    private void ReleaseCrosswalk()
    {
        if (claimedTraffic != null && claimedCrosswalk >= 0) claimedTraffic.Release(claimedCrosswalk, CrossingCommitted);
        claimedTraffic = null;
        claimedCrosswalk = -1;
        claimedPoint = -1;
        CrossingCommitted = false;
    }

    // 길을 따라 한 걸음 (maxTravel보다 멀리 가지 않는다)
    private void Walk(float dt, RoadTraffic traffic, List<WalkPerson> others, float maxTravel)
    {
        Vector2 position = Position;
        float budget = Mathf.Min(speed * dt, maxTravel);
        Vector2 segment = pointIndex > 0 ? points[pointIndex] - points[pointIndex - 1] : points[pointIndex] - position;
        float segLen = segment.magnitude;
        Vector2 dir = segLen > 0.01f ? segment / segLen : Heading;
        Vector2 right = new Vector2(dir.y, -dir.x);
        // 횡단보도 위이거나 차도 위에 있다: 줄을 서서 멈추지 않는다 (차도에 서 있으면 차를 막는다)
        bool crossing = (pointEdges[pointIndex] != null && pointEdges[pointIndex].kind == WalkEdgeKind.Crosswalk) || InRoad(traffic, position);

        float push, speedScale;
        Avoid(position, dir, right, crossing, traffic, PassingThrough ? null : others, out push, out speedScale);
        float limit = crossing ? MaxDodge * 0.5f : MaxDodge;
        dodge = Mathf.MoveTowards(dodge, Mathf.Clamp(push, -1f, 1f) * limit, DodgeRate * dt);
        budget *= speedScale;
        if (speedScale < 0.05f && Waiting == Wait.None) Waiting = Wait.Queue;

        // 서 있는 동안에도 옆으로는 비켜선다
        if (budget <= 0.0001f)
        {
            float lateral = Vector2.Dot(position - points[pointIndex], right);
            position += right * (Mathf.MoveTowards(lateral, dodge, DodgeRate * dt) - lateral);
        }

        Vector2 start = position;
        // 차가 목표 쪽을 바로 막고 있으면 선다 (차를 향해 걷다가 밀려나기만 하지 않게). 지나가는 차는 지나갈 때까지 기다리고,
        // 서 있는 차가 계속 막고 있으면 제자리걸음으로 보고 잠깐 지나쳐 간다 (잠깐 겹쳐 보여도 차와 사람이 서로 기다리며 갇히지 않게)
        bool moving;
        bool ghostCars = PassingThrough && crossing;
        if (budget > 0f && traffic != null && !ghostCars && CarInTheWay(traffic, position, points[pointIndex] + right * dodge, out moving))
        {
            if (moving) Waiting = Wait.Car; // 지나가는 차를 기다린다 (제자리걸음으로 치지 않는다)
            budget = 0f;
        }
        while (pointIndex < points.Count && budget > 0f)
        {
            Vector2 target = points[pointIndex] + right * dodge;
            float distance = Vector2.Distance(position, target);
            if (distance > budget)
            {
                position += (target - position) * (budget / distance);
                budget = 0f;
                break;
            }
            position = target;
            budget -= distance;
            pointIndex++;
        }

        Vector2 moved = position - start; // 옆으로만 비켜선 것은 걸음으로 치지 않는다
        Vector2 separated = PassingThrough ? position : Separate(position, dt);
        if (crossing)
        {
            // 차도 위에서는 뒤로 밀리지 않는다 (도보에 몰린 사람들에게 밀려 차도로 되돌아가지 않게)
            Vector2 offset = separated - position;
            float back = Vector2.Dot(offset, dir);
            if (back < 0f) offset -= dir * back;
            separated = position + offset;
        }
        position = separated;
        if (!float.IsPositiveInfinity(maxTravel))
        {
            // 횡단보도 앞에서 기다리는 중: 뒤에서 밀려도 대기 자리보다 앞(차도 쪽)으로 나가지 않는다
            float forward = Vector2.Dot(position - Position, dir);
            if (forward > maxTravel) position -= dir * (forward - maxTravel);
        }
        // 건너는 중이 아니면 오른쪽으로 도는 차가 지나가는 자리(모퉁이 도보 위) 밖에 선다
        if (!CrossingCommitted && traffic != null) position = traffic.KeepOutOfTurns(position, TurnClearance, 3f * dt);
        if (traffic != null && !ghostCars) position = PushOutOfCars(traffic, position);
        Position = position;
        CurrentSpeed = moved.magnitude / Mathf.Max(dt, 0.0001f);
        if (moved.sqrMagnitude > 0.000001f) Heading = moved / moved.magnitude;
    }

    /// <summary>
    /// 앞에 있는 사람들과 차를 보고 옆으로 비켜설 쪽(+ 오른쪽, - 왼쪽)과 속도 배율을 정한다.
    /// 마주 오는 사람은 서로 자기 오른쪽으로, 서 있는 사람은 그 사람이 없는 쪽으로 돌고, 바로 앞에 서 있으면 그 뒤에 줄을 선다
    /// (횡단보도 위에서는 줄을 서지 않는다). 같은 쪽으로 가는 앞사람은 내가 더 빠르면 왼쪽으로 앞지르고 아니면 따라간다.
    /// 차는 그 차가 없는 쪽으로 비켜 가되 멈춰 기다리지 않는다 (차가 사람을 보고 서므로 서로 기다리지 않게).
    /// </summary>
    private void Avoid(Vector2 position, Vector2 dir, Vector2 right, bool onCrosswalk, RoadTraffic traffic, List<WalkPerson> others, out float push, out float speedScale)
    {
        push = 0f;
        speedScale = 1f;
        foreach (WalkAgent other in crowd)
        {
            if (other == this || !other.Active || PassingThrough) continue;
            // 같은 횡단보도를 기다리는 사람 뒤에서만 줄을 선다 (다른 길로 가는 사람은 기다리는 사람을 비켜 지나간다)
            bool sameQueue = claimedCrosswalk >= 0 && other.claimedCrosswalk == claimedCrosswalk && !other.CrossingCommitted && !CrossingCommitted;
            AvoidOne(other.Position - position, other.Heading, other.CurrentSpeed, dir, right, onCrosswalk || !sameQueue, ref push, ref speedScale);
        }
        if (others != null)
        {
            foreach (WalkPerson p in others)
            {
                float s = p.velocity.magnitude;
                AvoidOne(p.position - position, s > 0.05f ? p.velocity / s : dir, s, dir, right, true, ref push, ref speedScale);
            }
        }
        if (traffic == null) return;
        foreach (RoadDriver car in traffic.Drivers)
        {
            if (car.Finished) continue;
            Vector2 near = ClosestPointOnCar(car, position) - position;
            if (near.sqrMagnitude > AvoidRange * AvoidRange) continue;
            float ahead = Vector2.Dot(near, dir), side = Vector2.Dot(near, right);
            if (ahead > -0.1f && ahead < 1.2f && Mathf.Abs(side) < 0.6f)
                push += Mathf.Abs(side) < 0.05f ? tieBreak * 2f : (side > 0f ? -2f : 2f);
        }
    }

    // noQueue = 서 있는 사람 뒤에 줄을 서지 않고 비켜 지나간다 (횡단보도·차도 위, 또는 다른 곳으로 가는 사람)
    private void AvoidOne(Vector2 rel, Vector2 otherHeading, float otherSpeed, Vector2 dir, Vector2 right, bool noQueue, ref float push, ref float speedScale)
    {
        if (rel.sqrMagnitude > AvoidRange * AvoidRange) return;
        float ahead = Vector2.Dot(rel, dir);
        if (ahead < -0.1f) return;                          // 내 뒤에 있다
        float side = Vector2.Dot(rel, right);
        if (Mathf.Abs(side) > PersonalSpace) return;        // 옆으로 충분히 떨어져 있다

        bool moving = otherSpeed > 0.3f; // 제자리에서 조금씩 밀리는 사람은 서 있는 것으로 본다
        bool sameWay = moving && Vector2.Dot(otherHeading, dir) > 0.3f;
        if (moving && !sameWay)
        {
            push += 1f;                                     // 마주 오는 사람: 오른쪽으로 비켜 지나간다
        }
        else if (!moving)
        {
            push += Mathf.Abs(side) < 0.05f ? tieBreak : (side > 0f ? -1f : 1f);
            if (!noQueue && ahead > 0.15f && Mathf.Abs(side) < 0.45f)
                speedScale = Mathf.Min(speedScale, Mathf.Clamp((ahead - 0.6f) / 0.5f, 0f, 1f));
        }
        else if (speed > otherSpeed + 0.15f || noQueue) push -= 1f; // 느린 앞사람: 왼쪽으로 앞지른다 (차도 위에서는 속도를 늦추지 않고 앞지른다)
        else speedScale = Mathf.Min(speedScale, Mathf.Clamp((ahead - 0.6f) / 0.6f, 0f, 1f)); // 뒤에서 따라간다
    }

    // 다른 행인이 MinSeparation보다 가까우면 그만큼 떨어지도록 밀어낸다. 양쪽이 같은 계산을 하므로 서로 절반씩 물러난다
    // (제자리걸음에서 벗어나려고 지나쳐 걷는 사람은 밀리지 않고 지나가고, 주변 사람이 비켜선다)
    private Vector2 Separate(Vector2 position, float dt)
    {
        Vector2 offset = Vector2.zero;
        foreach (WalkAgent other in crowd)
        {
            if (other == this || !other.Active) continue;
            Vector2 d = position - other.Position;
            float dist = d.magnitude;
            if (dist >= MinSeparation) continue;
            Vector2 away = dist > 0.001f ? d / dist : new Vector2(-Heading.y, Heading.x) * tieBreak;
            offset += away * ((MinSeparation - dist) * 0.5f);
        }
        float max = 2f * dt;
        float len = offset.magnitude;
        if (len > max) offset = offset * (max / len);
        return position + offset;
    }

    // 목표로 가는 곧은 길을 차 몸이 막고 있고 그 차에 가까이 붙어 있는지 (moving = 지나가는 차)
    private bool CarInTheWay(RoadTraffic traffic, Vector2 position, Vector2 target, out bool moving)
    {
        moving = false;
        const float Clear = BodyRadius + 0.1f;
        foreach (RoadDriver car in traffic.Drivers)
        {
            if (car.Finished) continue;
            if ((ClosestPointOnCar(car, position) - position).sqrMagnitude > 1.2f * 1.2f) continue;
            Vector2 f = car.Forward, r = new Vector2(f.y, -f.x);
            Vector2 p = position - car.Position, t = target - car.Position;
            if (!SegmentHitsBox(Vector2.Dot(p, f), Vector2.Dot(p, r), Vector2.Dot(t, f), Vector2.Dot(t, r), car.HalfLength + Clear, car.HalfWidth + Clear)) continue;
            moving = car.StillTime < 1.5f;
            return true;
        }
        return false;
    }

    // 선분 (pu,pv)→(tu,tv)가 가운데가 원점이고 반폭이 (hu, hv)인 네모를 지나는지 (양 끝이 네모 안이면 지나는 것으로 본다)
    private static bool SegmentHitsBox(float pu, float pv, float tu, float tv, float hu, float hv)
    {
        float t0 = 0f, t1 = 1f;
        float du = tu - pu, dv = tv - pv;
        if (!Clip(-du, pu + hu, ref t0, ref t1) || !Clip(du, hu - pu, ref t0, ref t1)) return false;
        if (!Clip(-dv, pv + hv, ref t0, ref t1) || !Clip(dv, hv - pv, ref t0, ref t1)) return false;
        return t0 <= t1;
    }

    private static bool Clip(float denom, float numer, ref float t0, ref float t1)
    {
        if (Mathf.Abs(denom) < 0.000001f) return numer >= 0f;
        float t = numer / denom;
        if (denom > 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
        else { if (t < t0) return false; if (t < t1) t1 = t; }
        return true;
    }

    // 차도 위(횡단보도 띠 안)인지
    private static bool InRoad(RoadTraffic traffic, Vector2 p)
    {
        if (traffic == null) return false;
        foreach (RoadTraffic.Crosswalk c in traffic.Crosswalks)
            if (RoadTraffic.Inside(c, p, 0f, 0.3f)) return true;
        return false;
    }

    /// <summary>차 몸(네모)에서 point에 가장 가까운 점.</summary>
    public static Vector2 ClosestPointOnCar(RoadDriver car, Vector2 point)
    {
        Vector2 f = car.Forward, r = new Vector2(f.y, -f.x);
        Vector2 rel = point - car.Position;
        float u = Mathf.Clamp(Vector2.Dot(rel, f), -car.HalfLength, car.HalfLength);
        float v = Mathf.Clamp(Vector2.Dot(rel, r), -car.HalfWidth, car.HalfWidth);
        return car.Position + f * u + r * v;
    }

    /// <summary>사람(반지름 BodyRadius)이 차 몸과 겹치면 차 밖으로 밀어낸 자리 (사람은 차를 밀지 못하고, 차가 사람을 민다).</summary>
    public static Vector2 PushOutOfCars(RoadTraffic traffic, Vector2 position)
    {
        foreach (RoadDriver car in traffic.Drivers)
        {
            if (car.Finished) continue;
            Vector2 f = car.Forward, r = new Vector2(f.y, -f.x);
            Vector2 rel = position - car.Position;
            float u = Vector2.Dot(rel, f), v = Vector2.Dot(rel, r);
            float hl = car.HalfLength + BodyRadius, hw = car.HalfWidth + BodyRadius;
            if (Mathf.Abs(u) >= hl || Mathf.Abs(v) >= hw) continue;
            // 서 있는 차는 가장 덜 들어간 쪽으로 밀어낸다. 움직이는 차는 옆으로 밀어낸다
            // (앞으로 밀면 사람이 차에 떠밀려 끌려가 교차로 한가운데까지 가게 된다)
            float outU = hl - Mathf.Abs(u), outV = hw - Mathf.Abs(v);
            bool movingCar = Mathf.Abs(car.Speed) > 0.1f;
            if (outU < outV && !movingCar) position += f * ((u >= 0f ? 1f : -1f) * outU);
            else position += r * ((v >= 0f ? 1f : (v < 0f ? -1f : 1f)) * outV);
        }
        return position;
    }
}
