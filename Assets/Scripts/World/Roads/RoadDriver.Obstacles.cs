using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>길을 막은 물체 하나 (차가 돌아갈 길을 정할 때 그 크기를 쓴다).</summary>
public struct RoadObstacle
{
    public Vector2 min, max; // 물체를 감싸는 네모의 두 모서리
    public bool isPerson;
}

/// <summary>
/// 차의 "눈". 차가 지나가려는 자리들에 무언가 있는지 알려 준다. 게임에서는 RoadCar가 물리 검사로 답한다.
/// </summary>
public interface IRoadSensor
{
    /// <summary>
    /// 차를 centers[i] 자리에 yaws[i] 각도로 차례로 놓아 볼 때, 처음으로 무언가와 닿는 순서(i)를 돌려준다. 끝까지 비어 있으면 -1.
    /// margin = 차 옆으로 두는 여유, personMargin = 사람에게 두는 여유.
    /// includeLaneCars가 false면 자기 차선을 정상적으로 달리는 차는 보지 않는다 (그런 차와의 간격은 RoadTraffic이 맡는다).
    /// </summary>
    int FirstBlockedPose(RoadDriver me, List<Vector2> centers, List<float> yaws, float margin, float personMargin,
        bool includeLaneCars, out RoadObstacle obstacle);

    /// <summary>
    /// center를 중심으로 한 변이 size인 네모 안에, 길을 낼 수 없는 것(건물, 벽, 서 있는 차)이 없는지.
    /// 도로 밖에서 길을 찾을 때 쓴다. 사람과 달리는 차는 따지지 않는다 (그건 가는 동안 앞을 살피며 피한다).
    /// </summary>
    bool IsAreaFree(RoadDriver me, Vector2 center, float size);
}

// 장애물 대응: 길을 막은 물체나 사람 앞에서 서고, 경적을 울리고, 그래도 안 비키면 옆으로 돌아간다.
// 돌아갈 길이 안 나오면 조금 물러나서 다시 살피고, 교차로 건너편이 오래 막혀 있으면 목적지를 바꾼다.
public partial class RoadDriver
{
    /// <summary>차의 눈 (없으면 장애물을 보지 않는다).</summary>
    public IRoadSensor Sensor;

    /// <summary>
    /// 이 자리의 사람 때문에 설지: 차선을 따라 도로를 달리는 동안은 차도 위의 사람만 본다 (도보에 선 사람 때문에 서면
    /// 모퉁이를 도는 차가 횡단보도 위에서 서고, 그 횡단보도의 사람들은 차를 기다리게 된다).
    /// 차선을 벗어나 움직일 때(주차장, 돌아가기, 돌아오기)는 모든 사람을 본다.
    /// </summary>
    public bool CaresAboutPerson(Vector2 position)
    {
        if (traffic == null || Maneuvering || Detouring || Rejoining || PlayerControlled) return true;
        return traffic.IsOnRoad(position);
    }
    /// <summary>경적을 울릴 때 불린다.</summary>
    public Action<RoadDriver> OnHonk;

    /// <summary>옆으로 돌아가는 중인지.</summary>
    public bool Detouring { get; private set; }
    /// <summary>돌아갈 길을 내려고 뒤로 물러나는 중인지.</summary>
    public bool Reversing { get; private set; }
    /// <summary>길이 막혀 서 있는 중인지.</summary>
    public bool BlockedByObstacle { get; private set; }
    /// <summary>버려진 차 (플레이어가 세워 두고 내린 차 등). 다른 차들은 이 차를 장애물로 보고 돌아간다.</summary>
    public bool Abandoned;
    /// <summary>다른 차들이 이 차를 "차선 위의 앞차"가 아니라 "피해 갈 물체"로 봐야 하는지.</summary>
    public bool ActsAsObstacle => Detouring || Reversing || Abandoned || Maneuvering || Parked || PlayerControlled || Rejoining;
    /// <summary>마지막으로 돌아갈 길을 찾지 못한 까닭 (후보마다 왜 안 됐는지). 찾았으면 null. 콘솔에 남겨 확인하는 용도.</summary>
    public string LastDetourFailure { get; private set; }

    /// <summary>지금 돌아가는 길 (돌아가는 중이 아니면 비어 있다). 화면에 그려 확인하는 용도.</summary>
    public IReadOnlyList<Vector2> DetourPath => detourPath;

    private const float ProbeSpacing = 0.6f;

    private float clock;                 // 주행을 시작한 뒤 흐른 시간
    private float probeTimer;
    private float obstacleFree = float.PositiveInfinity; // 앞의 물체에 닿기 전까지 갈 수 있는 거리
    private RoadObstacle obstacle;
    private float blockedTime;           // 막혀서 서 있은 시간
    private float lastHonk = -999f;
    private int honks;                   // 이번 막힘에서 경적을 울린 횟수
    private float nextPlanTime;
    private float reversed;              // 이번에 뒤로 물러난 거리
    private float reverseGoal;           // 이만큼 앞이 빌 때까지 물러난다
    private float keepBack;              // 물러난 뒤에는 다시 다가가지 않고 이 거리를 지킨다 (그 자리에서 돌아갈 길을 찾는다)
    private float exitBlockedTime;

    private readonly List<Vector2> detourPath = new List<Vector2>();
    private float detourLength;
    private float detourDistance;        // 돌아가는 길 위에서 뒷바퀴 축이 온 거리
    private float detourEndStation;      // 돌아가는 길이 끝나는 자리 (차선 시작점에서의 거리)
    private readonly List<Vector2> probeCenters = new List<Vector2>();
    private readonly List<float> probeYaws = new List<float>();

    private void ResetObstacleState()
    {
        clock = 0f;
        probeTimer = 0f;
        obstacleFree = float.PositiveInfinity;
        blockedTime = 0f;
        lastHonk = -999f;
        honks = 0;
        nextPlanTime = 0f;
        reversed = 0f;
        keepBack = 0f;
        exitBlockedTime = 0f;
        Detouring = false;
        Reversing = false;
        BlockedByObstacle = false;
        Abandoned = false;
        detourPath.Clear();
    }

    // 지금 따라가는 길(차선 또는 돌아가는 길) 위에서, 뒷바퀴 축보다 ahead만큼 앞선 자리
    private Vector2 SampleReference(float ahead)
    {
        if (!Detouring) return SampleRoute(LaneDistance + ahead);

        float s = detourDistance + ahead;
        if (s >= detourLength) return SampleRoute(detourEndStation + (s - detourLength)); // 돌아가는 길이 끝나면 차선으로 이어진다

        s = Mathf.Max(0f, s);
        for (int i = 1; i < detourPath.Count; i++)
        {
            float segment = Vector2.Distance(detourPath[i - 1], detourPath[i]);
            if (s <= segment || i == detourPath.Count - 1)
                return detourPath[i - 1] + (detourPath[i] - detourPath[i - 1]) * (segment > 0.0001f ? s / segment : 0f);
            s -= segment;
        }
        return detourPath[detourPath.Count - 1];
    }

    // 돌아가는 길 위에서 어디까지 왔는지 갱신한다. 끝까지 왔으면 평소 차선 주행으로 돌아간다
    private void UpdateDetourProgress()
    {
        if (!Detouring) return;

        Vector2 rear = RearAxle;
        float best = float.MaxValue, walked = 0f, found = detourDistance;
        for (int i = 1; i < detourPath.Count; i++)
        {
            Vector2 delta = detourPath[i] - detourPath[i - 1];
            float segment = delta.magnitude;
            if (segment < 0.0001f) continue;

            float along = Mathf.Clamp(Vector2.Dot(rear - detourPath[i - 1], delta / segment), 0f, segment);
            float sqr = (rear - (detourPath[i - 1] + delta / segment * along)).sqrMagnitude;
            if (sqr < best)
            {
                best = sqr;
                found = walked + along;
            }
            walked += segment;
        }
        detourDistance = Mathf.Max(detourDistance, found);

        if (detourDistance >= detourLength - 0.05f)
        {
            Detouring = false;
            detourPath.Clear();
            blockedTime = 0f;
            honks = 0;
        }
    }

    /// <summary>
    /// 앞의 물체에 맞춰 속도를 제한한다. 막혀서 서 있으면 경적을 울리고, 그래도 안 비키면 돌아갈 길을 찾는다.
    /// 뒤로 물러나는 중이면 음수(후진 속도)를 돌려준다.
    /// </summary>
    private float ApplyObstacles(float limit, float dt)
    {
        BlockedByObstacle = false;
        if (Sensor == null) return limit;

        // 앞을 살핀다 (살피는 사이에는 달린 만큼 거리를 줄여 둔다)
        obstacleFree -= Speed * dt;
        probeTimer -= dt;
        if (probeTimer <= 0f)
        {
            probeTimer = settings.probeInterval;
            Probe();
        }

        float wanted = Detouring ? 1f : Mathf.Max(keepBack, obstacle.isPerson ? settings.personGap : settings.obstacleGap);
        if (Reversing) return ContinueReverse(reverseGoal, dt);
        if (Detouring) limit = Mathf.Min(limit, settings.detourSpeed);

        if (float.IsPositiveInfinity(obstacleFree))
        {
            // 막고 있던 것이 사라졌다: 처음부터 다시
            blockedTime = 0f;
            honks = 0;
            reversed = 0f;
            keepBack = 0f;
            return limit;
        }

        float room = obstacleFree - wanted;
        limit = Mathf.Min(limit, room > 0f ? Mathf.Sqrt(2f * Mathf.Max(0.1f, settings.comfortBraking) * room) : 0f);

        if (room < 0.4f && Speed < 0.1f)
        {
            // 막혀서 서 있다: 먼저 경적, 그래도 안 비키면 돌아간다
            BlockedByObstacle = true;
            blockedTime += dt;
            if (honks < settings.maxHonks && blockedTime >= settings.honkWait && clock - lastHonk >= settings.honkCooldown)
            {
                lastHonk = clock;
                honks++;
                if (OnHonk != null) OnHonk(this);
            }

            float patience = Detouring ? 2f : settings.honkWait + settings.detourPatience;
            // 횡단보도를 건너는 사람 때문이면 돌아가거나 물러나지 않고 기다린다 (사람이 우선, 곧 지나간다).
            // 그래도 사람이 한참(8초) 비키지 않으면(횡단보도 한가운데 서 있는 플레이어 등) 평소처럼 돌아간다
            bool crossingPerson = ObstacleIsCrossingPerson() && blockedTime < CrossingPersonPatience;
            if (settings.allowDetour && honks > 0 && blockedTime >= patience && clock >= nextPlanTime && !crossingPerson)
            {
                nextPlanTime = clock + 1f;
                // 돌아갈 길이 안 나오면 뒤로 물러나 옆으로 빠질 공간을 만든 뒤 다시 찾는다
                if (!TryPlanDetour()) TryStartReverse(wanted + 2.5f);
            }
        }
        else if (room > 1f && keepBack <= 0f)
        {
            // 앞의 것이 움직여서 간격이 벌어졌다 (물러나서 벌어진 것은 빼고)
            blockedTime = 0f;
            honks = 0;
            reversed = 0f;
        }
        return limit;
    }

    // 지금 따라가는 길을 따라 차를 조금씩 앞에 놓아 보며, 어디서 무언가에 닿는지 확인한다
    private void Probe()
    {
        float braking = Mathf.Max(0.1f, settings.comfortBraking);
        // 물러나서 기다리는 중이면 그만큼 더 멀리 본다 (안 그러면 앞의 것이 사라졌다고 착각하고 다시 다가간다)
        float look = Speed * Speed / (2f * braking) + Mathf.Max(Mathf.Max(settings.obstacleGap, settings.personGap), keepBack) + 4f;
        int count = Mathf.CeilToInt(look / ProbeSpacing);

        probeCenters.Clear();
        probeYaws.Clear();
        for (int k = 1; k <= count; k++)
        {
            Vector2 rear = SampleReference(k * ProbeSpacing);
            Vector2 heading = SampleReference(k * ProbeSpacing + 0.5f) - rear;
            heading = heading.sqrMagnitude > 0.000001f ? heading / heading.magnitude : Forward;
            probeCenters.Add(rear + heading * settings.rearAxleOffset);
            probeYaws.Add(Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f);
        }

        // 돌아가는 중에는 차선을 벗어나 있으므로, 차선 위를 정상적으로 달리는 차도 직접 봐야 한다
        RoadObstacle found;
        int index = Sensor.FirstBlockedPose(this, probeCenters, probeYaws, settings.sideMargin, settings.personMargin, Detouring || Rejoining, out found);
        if (index < 0)
        {
            obstacleFree = float.PositiveInfinity;
        }
        else
        {
            obstacleFree = index * ProbeSpacing;
            obstacle = found;
        }
    }

    // 돌아갈 길이 안 나왔을 때: 앞의 물체와의 거리가 goal이 될 때까지 뒤로 물러나서 옆으로 빠질 공간을 만든다
    private void TryStartReverse(float goal)
    {
        if (reversed >= settings.reverseDistance || obstacleFree >= goal - 0.3f) return;
        if (RouteIndex >= route.Count || graph.lanes[route[RouteIndex]].kind != RoadLaneKind.Road) return;
        if (!IsRearClear()) return;
        reverseGoal = goal;
        Reversing = true;
    }

    private float ContinueReverse(float wanted, float dt)
    {
        bool enough = float.IsPositiveInfinity(obstacleFree) || obstacleFree >= wanted;
        if (enough || reversed >= settings.reverseDistance || LaneDistance <= 0.5f || !IsRearClear())
        {
            Reversing = false;
            keepBack = float.IsPositiveInfinity(obstacleFree) ? 0f : Mathf.Min(obstacleFree, reverseGoal); // 물러난 자리를 지킨다 (다시 다가가지 않는다)
            nextPlanTime = clock; // 물러났으니 바로 다시 길을 찾아본다
            return 0f;
        }
        reversed += Mathf.Abs(Speed) * dt;
        return -1.5f;
    }

    // 바로 뒤가 비어 있는지 (뒤에 붙어 선 차가 있으면 물러나지 않는다)
    private bool IsRearClear()
    {
        probeCenters.Clear();
        probeYaws.Clear();
        for (int k = 1; k <= 2; k++)
        {
            probeCenters.Add(Position - Forward * (0.8f * k));
            probeYaws.Add(Yaw);
        }
        RoadObstacle ignored;
        return Sensor.FirstBlockedPose(this, probeCenters, probeYaws, settings.sideMargin, settings.personMargin, true, out ignored) < 0;
    }

    // 돌아갈 때 차선 중앙에서 옆으로 비키는 거리의 후보 (왼쪽이 +). 앞에 있는 것부터 시도한다:
    // 차선 안에서 살짝 → 반대 차선 → 오른쪽 길가 → 오른쪽 잔디 → 왼쪽 잔디(반대 차선 너머) → 더 먼 오른쪽 잔디
    private static readonly float[] DetourOffsets = { 1.8f, 2.5f, -1.8f, -2.75f, 5f, -4.25f };

    /// <summary>
    /// 지금 차선 위에서, 막은 물체를 옆으로 비켜 지나갔다가 차선으로 돌아오는 길을 만든다. 만들었으면 true.
    /// 길의 모양: 옆으로 부드럽게 빠짐 → 물체 옆을 곧게 지남 → 부드럽게 복귀. 후보마다 차를 놓아 보며 비어 있는 첫 길을 고른다.
    /// 교차로 안이나 정지선 직전에서는 돌아가지 않는다 (그 자리에서 기다린다).
    /// </summary>
    private bool TryPlanDetour()
    {
        if (RouteIndex >= route.Count) return false;
        int laneIndex = route[RouteIndex];
        RoadLane lane = graph.lanes[laneIndex];
        if (lane.kind != RoadLaneKind.Road || lane.points.Count < 2 || lane.length < 0.001f)
        {
            LastDetourFailure = "교차로 안에서는 돌아가지 않음";
            return false;
        }

        Vector2 origin = lane.points[0];
        Vector2 dir = (lane.points[lane.points.Count - 1] - origin) / lane.length;
        Vector2 left = new Vector2(-dir.y, dir.x);

        float start, startOffset;
        graph.Project(laneIndex, RearAxle, out start, out startOffset);

        // 물체가 차선 방향으로 어디까지 뻗어 있는지
        float obstacleEnd = Mathf.Max(
            Mathf.Max(Vector2.Dot(obstacle.min - origin, dir), Vector2.Dot(obstacle.max - origin, dir)),
            Mathf.Max(Vector2.Dot(new Vector2(obstacle.min.x, obstacle.max.y) - origin, dir), Vector2.Dot(new Vector2(obstacle.max.x, obstacle.min.y) - origin, dir)));
        float lastStation = lane.length - FrontFromAxle - 1f; // 정지선(또는 차선 끝) 전에 차선으로 돌아와 있어야 한다

        List<Vector2> points = new List<Vector2>();
        System.Text.StringBuilder why = new System.Text.StringBuilder();
        foreach (float offset in DetourOffsets)
        {
            if (Mathf.Abs(offset - startOffset) < 0.5f) continue; // 이미 그만큼 비켜 있는데 막혔다

            // 옆으로 빠지는 구간의 길이: 많이 비킬수록 길게 (너무 급하게 꺾이지 않도록)
            float rampOut = Mathf.Clamp(Mathf.Sqrt(20f * Mathf.Abs(offset - startOffset)), 3f, 12f);
            float rampBack = Mathf.Clamp(Mathf.Sqrt(20f * Mathf.Abs(offset)), 3f, 12f);
            float holdStart = start + rampOut;
            float holdEnd = Mathf.Max(holdStart, obstacleEnd + RearOverhang + 1.5f);
            float end = holdEnd + rampBack;
            if (end > lastStation)
            {
                why.Append(offset.ToString("+0.0;-0.0")).Append("칸: 정지선(또는 차선 끝)까지 돌아올 거리가 모자람. ");
                continue;
            }

            points.Clear();
            for (float s = start; ; s += 0.5f)
            {
                s = Mathf.Min(s, end);
                float side = s < holdStart ? Mathf.Lerp(startOffset, offset, Smooth((s - start) / rampOut))
                    : s <= holdEnd ? offset
                    : Mathf.Lerp(offset, 0f, Smooth((s - holdEnd) / rampBack));
                points.Add(origin + dir * s + left * side);
                if (s >= end) break;
            }

            // 그 길을 따라 차를 놓아 보며 비어 있는지 확인한다
            probeCenters.Clear();
            probeYaws.Clear();
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 heading = i < points.Count - 1 ? points[i + 1] - points[i] : dir;
                heading = heading.sqrMagnitude > 0.000001f ? heading / heading.magnitude : dir;
                probeCenters.Add(points[i] + heading * settings.rearAxleOffset);
                probeYaws.Add(Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f);
            }

            // 반대 차선을 쓰는 길이면, 지나가는 동안 마주 오는 차가 없도록 그 차선의 앞쪽도 비어 있어야 한다
            if (offset > 0.6f && offset < 4.3f)
            {
                float yaw = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                for (float s = holdEnd + 2f; s <= holdEnd + 18f; s += 2f)
                {
                    probeCenters.Add(origin + dir * s + left * offset);
                    probeYaws.Add(yaw);
                }
            }

            RoadObstacle blocking;
            if (Sensor.FirstBlockedPose(this, probeCenters, probeYaws, settings.sideMargin, settings.personMargin, true, out blocking) >= 0)
            {
                Vector2 at = (blocking.min + blocking.max) * 0.5f;
                why.Append(offset.ToString("+0.0;-0.0")).Append("칸: (").Append(at.x.ToString("0.0")).Append(", ").Append(at.y.ToString("0.0"))
                   .Append(")의 ").Append(blocking.isPerson ? "사람" : "물체").Append("에 막힘. ");
                continue;
            }

            LastDetourFailure = null;
            detourPath.Clear();
            detourPath.AddRange(points);
            detourLength = 0f;
            for (int i = 1; i < detourPath.Count; i++) detourLength += Vector2.Distance(detourPath[i - 1], detourPath[i]);
            detourDistance = 0f;
            detourEndStation = end;
            Detouring = true;
            Reversing = false;
            keepBack = 0f;
            blockedTime = 0f;
            obstacleFree = float.PositiveInfinity;
            probeTimer = 0f;
            return true;
        }
        LastDetourFailure = why.Length > 0 ? why.ToString() : "돌아갈 후보가 없음";
        return false;
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// 정지선에 서 있는데 가려는 쪽이 오래 막혀 있을 때: 건너편이 비어 있는 다른 출구로 목적지를 바꾼다. 바꿨으면 true.
    /// </summary>
    private bool TryRerouteFromStopLine()
    {
        if (traffic == null || RouteIndex >= route.Count) return false;

        int stopNode = graph.lanes[route[RouteIndex]].to;
        int currentGoal = graph.lanes[route[route.Count - 1]].to;
        List<int> exits = graph.NodesOfKind(RoadNodeKind.Exit);
        List<int> candidate = new List<int>();

        for (int i = 0; i < exits.Count; i++)
        {
            int exit = exits[(i + Id) % exits.Count]; // 차마다 다른 출구부터 살펴서 한쪽으로 몰리지 않게 한다
            if (exit == currentGoal || !RoadRoutePlanner.FindRoute(graph, stopNode, exit, candidate)) continue;

            int exitLane = candidate.Count > 1 ? candidate[1] : -1;
            if (!traffic.IsLaneStartClear(exitLane, traffic.exitSpaceNeeded, this)) continue;

            route.RemoveRange(RouteIndex + 1, route.Count - RouteIndex - 1);
            route.AddRange(candidate);
            Rerouted++;
            return true;
        }
        return false;
    }

    /// <summary>목적지를 바꾼 횟수.</summary>
    public int Rerouted { get; private set; }

    // ── 횡단보도 (사람 우선) ──

    /// <summary>횡단보도에 있는 사람 때문에 서 있거나 설 참인지 (기즈모·시험용).</summary>
    public bool WaitingForCrosswalk { get; private set; }

    // 횡단보도 앞에서 이만큼 서서 기다리면 차례를 받는다 (사람이 끊임없이 와도 차가 지나갈 수 있게)
    private const float CrosswalkPatience = 5f;
    private float crosswalkWait;

    private struct CrosswalkAhead { public RoadTraffic.Crosswalk c; public float entry, exit; }
    private readonly List<CrosswalkAhead> crosswalksAhead = new List<CrosswalkAhead>();
    // 차례를 받은 횡단보도들: 그동안 아직 건너기 시작하지 않은 사람은 기다리고, 이 차는 이미 건너는 사람만 기다린다.
    // 차가 그 횡단보도를 다 지나가면 빠진다
    private readonly List<RoadTraffic.Crosswalk> crosswalkTurns = new List<RoadTraffic.Crosswalk>();

    // 지금 이 차를 세우고 있는 횡단보도 (없으면 null)
    private RoadTraffic.Crosswalk holdingCrosswalk;
    // 사람 때문이 아니라 앞차가 막혀 횡단보도 앞에서 서 있는 중 (그동안은 횡단보도 차례를 쓰지 않는다: 어차피 못 간다)
    private bool keepClearHold;

    /// <summary>
    /// 이 차가 그 횡단보도의 차례를 받아 지금 지나가려는 중인지 (사람은 그동안 건너기 시작하지 않는다).
    /// 교차로 앞에서 가장 먼저 온 차와 교차로 안의 차만 쓰고, 다른 곳의 사람이나 물체에 막혀 실제로 갈 수 없는 동안은 쓰지 않는다:
    /// 차례를 쥐고 서 있기만 하면 그 횡단보도의 사람들이 영영 기다리게 된다.
    /// </summary>
    public bool HasCrosswalkTurn(RoadTraffic.Crosswalk c)
    {
        if (Reversing || Detouring || keepClearHold || !crosswalkTurns.Contains(c)) return false;
        // 교차로 앞에서 가장 먼저 온 차와 교차로 안의 차만 차례를 쓴다 (여러 차가 서로 상대의 횡단보도를 막고 기다리지 않게).
        // 주차장을 드나드는 차(차선 밖)는 교차로와 상관없이 쓴다
        if (traffic != null && !Maneuvering && !traffic.MayUseCrosswalkTurn(this)) return false;
        if (BlockedByObstacle && !ObstacleOnTurnCrosswalk()) return false;
        return true;
    }

    // 지금 막고 있는 것이 차례를 받은 횡단보도 위의 사람인지 (그 사람이 건너가면 갈 수 있다)
    private bool ObstacleOnTurnCrosswalk()
    {
        if (!obstacle.isPerson) return false;
        Vector2 center = (obstacle.min + obstacle.max) * 0.5f;
        foreach (RoadTraffic.Crosswalk c in crosswalkTurns)
            if (RoadTraffic.Inside(c, center, 0f, 0.6f)) return true;
        return false;
    }

    private const float CrossingPersonPatience = 8f;

    // 지금 막고 있는 것이 횡단보도(차도 위 띠) 안의 사람인지
    private bool ObstacleIsCrossingPerson()
    {
        if (!obstacle.isPerson || traffic == null) return false;
        Vector2 center = (obstacle.min + obstacle.max) * 0.5f;
        foreach (RoadTraffic.Crosswalk c in traffic.Crosswalks)
            if (RoadTraffic.Inside(c, center, 0.3f, 0.6f)) return true;
        return false;
    }


    /// <summary>
    /// 앞 경로의 횡단보도를 보고 속도를 줄인다. sample(d) = 뒷바퀴 축에서 경로를 따라 d만큼 앞선 자리.
    /// 건너는 사람이나 건너려는 사람이 있으면 횡단보도 앞에서 선다. 사람이 없어도 앞차가 막혀 있어
    /// 들어가면 횡단보도 위에서 서게 되는 경우에는 들어가지 않고 그 앞에서 기다린다 (횡단보도를 막지 않는다).
    /// 횡단보도 둘이 차 길이보다 가깝게 이어지면(예: 교차로에서 오른쪽으로 돌 때) 한 덩어리로 보고 첫 횡단보도 앞에서 선다.
    /// 앞 범퍼가 이미 들어가 있는 횡단보도는 그대로 지나간다 (거기서 서면 사람이 지나갈 수 없다).
    /// </summary>
    private float ApplyCrosswalks(float limit, System.Func<float, Vector2> sample, float leadGap, float leadSpeed, float dt)
    {
        float stopAt = CrosswalkStop(sample, leadGap, leadSpeed, dt);
        if (stopAt < 0f) return limit;
        WaitingForCrosswalk = true;
        float braking = Mathf.Max(0.1f, settings.comfortBraking);
        return Mathf.Min(limit, Mathf.Sqrt(2f * braking * Mathf.Max(0f, stopAt - 0.4f)));
    }

    /// <summary>
    /// 정지선에 선 지금, 횡단보도 때문에 기다려야 하는지 (교차로 차례를 요청하기 전에 본다).
    /// 바로 앞 횡단보도뿐 아니라 교차로를 지나 나가는 쪽 횡단보도도 본다: 들어갔다가 교차로 안에서 사람을 기다리면 다른 차들이 못 들어간다.
    /// </summary>
    private bool CrosswalkHoldsStopLine(System.Func<float, Vector2> sample, float dt)
    {
        float stopAt = CrosswalkStop(sample, float.PositiveInfinity, 0f, dt, StopLineLookAhead);
        return stopAt >= 0f && stopAt < StopLineLookAhead;
    }

    // 정지선에서 볼 거리 (앞 범퍼에서): 교차로를 곧게 지나는 길(11칸)과 나가는 쪽 횡단보도까지
    private const float StopLineLookAhead = 15f;

    // 서야 할 자리 (앞 범퍼에서 경로를 따라 간 거리). 설 필요가 없으면 -1
    private float CrosswalkStop(System.Func<float, Vector2> sample, float leadGap, float leadSpeed, float dt, float atStopLine = 0f)
    {
        holdingCrosswalk = null;
        keepClearHold = false;
        if (traffic == null || traffic.Crosswalks.Count == 0) { crosswalkTurns.Clear(); return -1f; }
        float front = FrontFromAxle;
        float horizon = Mathf.Max(Speed * Speed / (2f * Mathf.Max(0.1f, settings.comfortBraking)) + 8f, atStopLine);
        const float Step = 0.25f;

        // 앞 범퍼가 아직 들어가지 않은 앞의 횡단보도들 (가까운 순서)
        crosswalksAhead.Clear();
        foreach (RoadTraffic.Crosswalk c in traffic.Crosswalks)
        {
            float reach = horizon + front + Vector2.Distance(c.a, c.b) + c.halfWidth + 2f;
            bool near = ((((c.a + c.b) * 0.5f) - Position).sqrMagnitude <= reach * reach);
            bool inside = near && RoadTraffic.Inside(c, sample(front), HalfWidth, 0f);
            float entry = -1f;
            if (near && !inside)
                for (float d = Step; d <= horizon; d += Step)
                    if (RoadTraffic.Inside(c, sample(front + d), HalfWidth, 0f)) { entry = d; break; }
            if (entry < 0f)
            {
                if (!inside) crosswalkTurns.Remove(c); // 다 지나갔다: 다시 사람 차례
                continue;
            }
            float exit = entry;
            while (exit < entry + 12f && RoadTraffic.Inside(c, sample(front + exit), HalfWidth, 0f)) exit += Step;
            int at = 0;
            while (at < crosswalksAhead.Count && crosswalksAhead[at].entry < entry) at++;
            crosswalksAhead.Insert(at, new CrosswalkAhead { c = c, entry = entry, exit = exit });
        }

        float carLength = HalfLength * 2f;
        for (int i = 0; i < crosswalksAhead.Count; i++)
        {
            CrosswalkAhead z = crosswalksAhead[i];
            bool turn = crosswalkTurns.Contains(z.c);
            bool people = turn ? z.c.crossing > 0 : z.c.claims > 0;
            bool stop = people;
            // 앞차가 서 있거나 거의 섰다: 횡단보도를 다 지난 뒤에 설 자리가 있어야 들어간다
            if (!stop && leadSpeed < 0.5f && !float.IsInfinity(leadGap)) stop = leadGap < z.exit + carLength + settings.minGap;
            if (!stop) continue;

            // 바로 앞 횡단보도와 사이가 차 길이보다 좁으면 그 앞에서 선다 (두 횡단보도 사이에 끼어 앞 것을 막지 않게)
            int first = i;
            while (first > 0 && crosswalksAhead[first - 1].exit + carLength + 0.3f > crosswalksAhead[first].entry) first--;
            float stopAt = crosswalksAhead[first].entry;

            // 사람 때문에 설 자리(또는 정지선)에 서서 오래 기다렸으면 그 덩어리의 차례를 받는다
            if (people && (stopAt < 1.5f || stopAt < atStopLine) && Mathf.Abs(Speed) < 0.1f)
            {
                crosswalkWait += dt;
                if (crosswalkWait >= CrosswalkPatience)
                    for (int k = first; k <= i; k++)
                        if (!crosswalkTurns.Contains(crosswalksAhead[k].c)) crosswalkTurns.Add(crosswalksAhead[k].c);
            }
            else if (!people && Mathf.Abs(Speed) > 0.5f) crosswalkWait = 0f;
            holdingCrosswalk = z.c;
            keepClearHold = !people;
            return stopAt;
        }
        if (Mathf.Abs(Speed) > 0.5f) crosswalkWait = 0f; // 정지선에 선 채로는 기다린 시간을 이어 간다 (교차로 순서를 기다리는 사이에 끊기지 않게)
        return -1f;
    }
}
