using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 차 한 대의 주행 계산: 도로 지도 위의 경로(차선들)를 따라 핸들을 꺾고 속도를 조절한다.
/// 물리나 Transform을 쓰지 않는 순수 계산이라 게임 밖에서도 그대로 돌려 볼 수 있다 (RoadCar가 결과를 차에 적용한다).
/// 차는 뒷바퀴 축을 기준으로 움직인다: 앞바퀴를 꺾은 만큼, 달린 거리에 비례해서 방향이 바뀐다 (서 있으면 돌지 않는다).
/// </summary>
public partial class RoadDriver
{
    [Serializable]
    public class Settings
    {
        [Header("Speed")]
        [Tooltip("직선 도로에서의 최고 속도 (칸/초)")]
        public float maxSpeed = 6f;
        [Tooltip("가속 (칸/초²)")]
        public float acceleration = 3.5f;
        [Tooltip("평소 감속: 정지선이나 굽은 길 앞에서 이 정도로 미리 줄인다 (칸/초²)")]
        public float comfortBraking = 4f;
        [Tooltip("최대 감속 (칸/초²)")]
        public float maxBraking = 12f;
        [Tooltip("굽은 길에서 허용하는 옆으로 쏠리는 힘. 낮추면 회전할 때 더 천천히 돈다")]
        public float cornerAcceleration = 2.5f;

        [Header("Body")]
        [Tooltip("앞뒤 바퀴 축 사이의 거리. 최소 회전 반경을 정한다")]
        public float wheelbase = 1.6f;
        [Tooltip("차 중심에서 뒷바퀴 축까지의 거리")]
        public float rearAxleOffset = 0.8f;
        [Tooltip("차 중심에서 앞 범퍼까지의 거리 (정지선에 범퍼를 맞춰 선다)")]
        public float frontBumperOffset = 1.25f;
        [Tooltip("차 폭 (주차장 안에서 서로 비켜 갈 거리를 정할 때 쓴다. 충돌 상자 폭과 같게)")]
        public float bodyWidth = 1.5f;
        [Tooltip("앞바퀴를 꺾을 수 있는 최대 각도")]
        public float maxSteeringAngle = 38f;
        [Tooltip("핸들을 돌리는 빠르기 (도/초)")]
        public float steeringAngleRate = 120f;

        [Header("Lane Tracking")]
        [Tooltip("차선으로 되돌아오는 거리. 클수록 완만하게 돌아온다")]
        public float trackingDistance = 2f;
        [Tooltip("속도에 비례해 위 거리를 늘리는 시간(초)")]
        public float trackingTime = 0.25f;
        [Tooltip("차선 복귀의 좌우 흔들림 억제 (1 이상 권장)")]
        public float trackingDamping = 1.15f;

        [Header("Stop Line")]
        [Tooltip("정지선에서 완전히 선 뒤 출발하기까지 기다리는 시간(초)")]
        public float stopLineWait = 0.6f;

        [Header("Following")]
        [Tooltip("서 있는 앞차와 띄우는 거리")]
        public float minGap = 1f;
        [Tooltip("깜빡이를 켜기 시작하는 거리 (회전할 교차로의 정지선까지)")]
        public float blinkerDistance = 10f;

        [Header("Obstacles")]
        [Tooltip("길을 막은 물체(서 있는 차, 건물 등) 앞에서 띄우는 거리. 옆으로 돌아 나갈 공간이 필요해서 앞차와의 간격보다 크다")]
        public float obstacleGap = 4f;
        [Tooltip("사람 앞에서 띄우는 거리")]
        public float personGap = 2.4f;
        [Tooltip("물체 옆을 지날 때 차 옆으로 두는 여유")]
        public float sideMargin = 0.1f;
        [Tooltip("사람 옆을 지날 때 두는 여유. 크면 도보 모퉁이에 서 있는 사람 때문에 도는 차가 횡단보도 위에서 선다")]
        public float personMargin = 0.1f;
        [Tooltip("앞을 살피는 간격(초)")]
        public float probeInterval = 0.1f;

        [Header("Honk and Detour")]
        [Tooltip("막혀서 선 뒤 이 시간(초)이 지나면 경적을 울린다")]
        public float honkWait = 1.5f;
        [Tooltip("경적을 다시 울리기까지의 시간(초)")]
        public float honkCooldown = 4f;
        [Tooltip("한 번 막혔을 때 경적을 울리는 최대 횟수 (그 뒤로는 조용히 기다린다)")]
        public int maxHonks = 3;
        [Tooltip("막혔을 때 옆으로 돌아간다 (끄면 비켜 줄 때까지 기다리기만 한다)")]
        public bool allowDetour = true;
        [Tooltip("경적을 울린 뒤 이 시간(초)을 더 기다려도 안 비키면 돌아간다")]
        public float detourPatience = 3f;
        [Tooltip("돌아가는 동안의 최고 속도")]
        public float detourSpeed = 3.5f;
        [Tooltip("돌아갈 길이 안 나올 때 뒤로 물러나는 최대 거리")]
        public float reverseDistance = 4f;

        [Header("Maneuvers (주차장 등 차선 밖에서 천천히 움직일 때)")]
        [Tooltip("앞바퀴를 꺾을 수 있는 최대 각도. 좁은 주차장에서 돌 수 있도록 도로 주행 때보다 크다")]
        public float maneuverSteeringAngle = 58f;
        [Tooltip("핸들을 돌리는 빠르기 (도/초). 천천히 움직이는 동안은 도로에서보다 빨리 돌린다")]
        public float maneuverSteeringRate = 260f;
        [Tooltip("다른 차나 사람 앞에서 띄우는 거리")]
        public float maneuverGap = 0.8f;

        [Header("Reroute")]
        [Tooltip("가려는 쪽이 오래 막혀 있으면 다른 출구로 목적지를 바꾼다 (목적지가 정해진 차는 끈다)")]
        public bool allowReroute = true;
        [Tooltip("정지선에서 이 시간(초) 넘게 건너편이 막혀 있으면 목적지를 바꾼다")]
        public float rerouteWait = 12f;
    }

    // ── 차의 상태 ──
    /// <summary>차 중심의 위치.</summary>
    public Vector2 Position;
    /// <summary>차가 향한 각도 (도). 0이면 위쪽(+y), 반시계 방향이 +. Rigidbody2D.rotation과 같은 기준.</summary>
    public float Yaw;
    public float Speed;
    /// <summary>앞바퀴가 꺾인 각도 (도, 왼쪽이 +).</summary>
    public float SteeringAngle;
    /// <summary>경로의 끝(목적지)에 도착했는지.</summary>
    public bool Finished { get; private set; }
    /// <summary>정지선에 서서 기다리는 중인지.</summary>
    public bool WaitingAtStopLine { get; private set; }
    /// <summary>true로 두면 그 자리에 선다 (시험용, 그리고 나중에 플레이어가 세워 둔 차 등에 쓴다).</summary>
    public bool Hold;
    /// <summary>만들어진 순서 번호 (같은 조건일 때 누가 먼저인지 가리는 데 쓴다).</summary>
    public int Id { get; private set; }
    /// <summary>뒷바퀴 축에서 앞 범퍼까지의 거리.</summary>
    public float FrontFromAxle => settings.rearAxleOffset + settings.frontBumperOffset;
    /// <summary>뒷바퀴 축에서 뒤 범퍼까지의 거리 (차 중심에서 앞뒤 범퍼까지의 거리는 같다고 본다).</summary>
    public float RearOverhang => settings.frontBumperOffset - settings.rearAxleOffset;
    /// <summary>차 길이의 절반 (중심에서 앞 범퍼까지).</summary>
    public float HalfLength => settings.frontBumperOffset;
    /// <summary>차 폭의 절반.</summary>
    public float HalfWidth => settings.bodyWidth * 0.5f;
    /// <summary>가장 세게 밟았을 때의 감속 (칸/초²). 사람이 건너도 될지 볼 때 쓴다.</summary>
    public float MaxBraking => settings.maxBraking;

    private static int nextId;
    private RoadTraffic traffic;

    // ── 경로 위의 진행 상황 ──
    /// <summary>지금 달리는 차선 (경로 안에서의 순서).</summary>
    public int RouteIndex { get; private set; }
    /// <summary>지금 차선의 시작점에서 뒷바퀴 축까지의 거리.</summary>
    public float LaneDistance { get; private set; }
    /// <summary>지금 따라가고 있는 기준점 (차선 위에서 뒷바퀴 축과 가장 가까운 자리). 화면에 그려 확인하는 용도.</summary>
    public Vector2 ReferencePoint { get; private set; }

    public IReadOnlyList<int> Route => route;

    private RoadGraph graph;
    private Settings settings;
    private readonly List<int> route = new List<int>();
    private int releasedStopNode = -1; // 이미 섰다가 출발한 정지선 (다시 서지 않는다)
    private float stopTimer;

    public Vector2 Forward => ForwardOf(Yaw);
    /// <summary>차 중심에서 뒷바퀴 축까지의 거리.</summary>
    public float RearAxleOffset => settings.rearAxleOffset;
    public Vector2 RearAxle => Position - Forward * settings.rearAxleOffset;

    /// <summary>지금 차선의 번호 (지도 기준). 경로가 없으면 -1.</summary>
    public int CurrentLane => RouteIndex < route.Count ? route[RouteIndex] : -1;

    /// <summary>
    /// 켜야 할 깜빡이 (Straight면 끈다).
    /// 도로: 회전 길을 도는 중이거나 회전할 교차로의 정지선이 가까우면 그 방향. 장애물을 돌아갈 때는 빠지는 쪽, 돌아오는 쪽.
    /// 차선 밖(주차장 등): 따라가는 길이 곧 꺾이는 방향. 뒤로 갈 때와 주차해 있을 때는 끈다.
    /// SignalOverride가 정해져 있으면 그것이 먼저다 (예: 주차장으로 꺾기 전, 출구에서 합류를 기다릴 때).
    /// </summary>
    public RoadTurn UpcomingTurn
    {
        get
        {
            if (Finished || PlayerControlled) return RoadTurn.Straight;
            if (HasSignalOverride) return SignalOverride;
            if (Parked) return RoadTurn.Straight;
            if (Maneuvering) return maneuverReverse ? RoadTurn.Straight : BendAhead(6f, 20f);
            if (Detouring) return BendAhead(4f, 8f);
            if (RouteIndex >= route.Count) return RoadTurn.Straight;

            RoadLane lane = graph.lanes[route[RouteIndex]];
            if (lane.kind == RoadLaneKind.Connector) return lane.turn;
            if (RouteIndex + 1 >= route.Count || lane.length - LaneDistance > settings.blinkerDistance) return RoadTurn.Straight;

            RoadLane next = graph.lanes[route[RouteIndex + 1]];
            return next.kind == RoadLaneKind.Connector ? next.turn : RoadTurn.Straight;
        }
    }

    /// <summary>깜빡이를 직접 정한다 (HasSignalOverride가 true인 동안 UpcomingTurn은 이 값을 돌려준다).</summary>
    public RoadTurn SignalOverride;
    public bool HasSignalOverride;

    // 지금 따라가는 길이 look 거리 안에서 처음으로 눈에 띄게 꺾이는 방향 (thresholdDegrees보다 많이 꺾일 때)
    private RoadTurn BendAhead(float look, float thresholdDegrees)
    {
        Vector2 start = SignalSample(0f);
        Vector2 heading = SignalSample(0.5f) - start;
        if (heading.sqrMagnitude < 0.000001f) return RoadTurn.Straight;

        for (float s = 0.5f; s <= look; s += 0.5f)
        {
            Vector2 later = SignalSample(s + 0.5f) - SignalSample(s);
            if (later.sqrMagnitude < 0.000001f) continue;

            float degrees = AngleBetween(heading, later) * Mathf.Rad2Deg;
            if (degrees > thresholdDegrees) return RoadTurn.Left;
            if (degrees < -thresholdDegrees) return RoadTurn.Right;
        }
        return RoadTurn.Straight;
    }

    private Vector2 SignalSample(float ahead)
    {
        return Maneuvering ? SampleManeuver(maneuverDistance + ahead) : SampleReference(ahead);
    }

    /// <summary>경로의 첫 차선 시작점에, 차선 방향을 보고 선 상태로 시작한다.</summary>
    public void Begin(RoadGraph roadGraph, List<int> lanes, Settings driveSettings)
    {
        Dispose(); // 다시 시작하는 경우 이전 등록을 지운다
        graph = roadGraph;
        settings = driveSettings;
        Id = nextId++;
        Hold = false;
        HasSignalOverride = false;
        route.Clear();
        route.AddRange(lanes);
        RouteIndex = 0;
        LaneDistance = 0f;
        Speed = 0f;
        SteeringAngle = 0f;
        releasedStopNode = -1;
        stopTimer = 0f;
        WaitingAtStopLine = false;
        ResetObstacleState();
        Finished = route.Count == 0;
        if (Finished) return;

        Vector2 point, direction;
        graph.Sample(route[0], 0f, out point, out direction);
        Yaw = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        Position = point + direction * settings.rearAxleOffset; // 뒷바퀴 축이 차선 시작점에 오도록
        ReferencePoint = point;

        traffic = graph.Traffic;
        traffic.Register(this);
    }

    /// <summary>이 차를 교통 관리에서 뺀다 (차가 사라질 때 부른다. 목적지에 도착하면 알아서 빠진다).</summary>
    public void Dispose()
    {
        if (traffic != null) traffic.Unregister(this);
        traffic = null;
    }

    /// <summary>서 있은 시간 (초). 움직이면 0.</summary>
    public float StillTime { get; private set; }

    /// <summary>dt초만큼 주행한다.</summary>
    public void Step(float dt)
    {
        StillTime = Mathf.Abs(Speed) < 0.05f ? StillTime + dt : 0f;
        if (Finished || dt <= 0f || PlayerControlled) return;
        if (Parked)
        {
            Speed = 0f;
            return;
        }
        if (Maneuvering)
        {
            StepManeuver(dt); // 차선을 벗어나 정해진 길을 따라가는 중 (주차장 드나들기 등)
            return;
        }

        UpdateProgress();
        if (Finished)
        {
            Speed = 0f;
            Dispose();
            return;
        }

        clock += dt;
        UpdateDetourProgress();

        // 기준: 차선(돌아가는 중이면 돌아가는 길) 위에서 뒷바퀴 축과 가장 가까운 자리의 위치, 방향, 굽은 정도
        Vector2 refPoint, refTangent;
        float refCurvature;
        ReferenceAt(0f, out refPoint, out refTangent, out refCurvature);
        ReferencePoint = refPoint;

        // 핸들: 차선에서 벗어난 거리와 방향이 어긋난 각도를 함께 줄인다. 굽은 길은 그 굽은 정도만큼 미리 꺾는다
        float look = Mathf.Max(0.5f, settings.trackingDistance + Mathf.Abs(Speed) * settings.trackingTime);
        float lateralError = Cross(refTangent, RearAxle - refPoint);
        float headingError = AngleBetween(refTangent, Forward);
        float curvature = refCurvature - lateralError / (look * look) - 2f * settings.trackingDamping * headingError / look;

        // 차선 밖에서 차선으로 돌아오는 중: 차선에 올라서고 방향이 맞으면 끝난다
        if (Rejoining && Mathf.Abs(lateralError) < 0.4f && Mathf.Abs(headingError) < 0.15f) Rejoining = false;

        float target = TargetSpeed(dt);
        if (Rejoining) target = Mathf.Min(target, settings.detourSpeed);
        float rate = target < Speed ? settings.maxBraking : settings.acceleration;
        Speed = Mathf.MoveTowards(Speed, target, rate * dt);

        Drive(Reversing ? 0f : curvature, dt); // 뒤로 물러날 때는 핸들을 풀고 곧게 간다
    }

    // 뒷바퀴 축이 경로 위 어디까지 왔는지 갱신한다. 차선 끝에 닿으면 다음 차선으로 넘어간다
    private void UpdateProgress()
    {
        while (true)
        {
            RoadLane lane = graph.lanes[route[RouteIndex]];
            float distance, lateral;
            graph.Project(route[RouteIndex], RearAxle, out distance, out lateral);
            // 평소에는 뒤로 돌아가지 않는다 (뒤로 물러나는 중에만 줄어든다)
            LaneDistance = Speed < 0f ? distance : Mathf.Max(LaneDistance, distance);

            if (LaneDistance < lane.length - 0.02f) return;
            if (RouteIndex >= route.Count - 1)
            {
                Finished = true;
                return;
            }
            RouteIndex++;
            LaneDistance = 0f;
        }
    }

    // 지금 낼 속도: 최고 속도에서, 앞의 굽은 길과 정지선에 맞춰 미리 줄인다
    private float TargetSpeed(float dt)
    {
        WaitingForCrosswalk = false;
        float limit = settings.maxSpeed;
        float braking = Mathf.Max(0.1f, settings.comfortBraking);

        // 앞의 굽은 길: 그 자리에 닿을 때까지 줄일 수 있는 속도로 제한한다
        float horizon = Speed * Speed / (2f * braking) + 3f;
        for (float d = 0f; d <= horizon; d += 0.75f)
        {
            Vector2 point, tangent;
            float bend;
            ReferenceAt(d, out point, out tangent, out bend);
            bend = Mathf.Abs(bend);
            if (bend < 0.001f) continue;

            float cornerSpeed = Mathf.Sqrt(settings.cornerAcceleration / bend);
            limit = Mathf.Min(limit, Mathf.Sqrt(cornerSpeed * cornerSpeed + 2f * braking * d));
        }

        // 정지선: 앞 범퍼를 선에 맞춰 완전히 선 다음, 잠깐 기다렸다가 출발한다
        WaitingAtStopLine = false;
        RoadLane lane = graph.lanes[route[RouteIndex]];
        if (graph.nodes[lane.to].kind == RoadNodeKind.StopLine && lane.to != releasedStopNode)
        {
            float stopAt = lane.length - (settings.rearAxleOffset + settings.frontBumperOffset);
            float remaining = stopAt - LaneDistance;
            if (remaining <= 0.08f && Speed < 0.05f)
            {
                WaitingAtStopLine = true;
                stopTimer += dt;
                if (stopTimer < settings.stopLineWait) return 0f;
                // 정지선 앞의 다른 자리(예: 주차장으로 꺾을 자리)에서 서서 기다리는 중이면 교차로 차례를 요청하지 않는다
                // (들어가지도 않으면서 차례를 받아 두면 다른 차들이 그 차를 기다리느라 못 간다)
                if (HasApproachPoint && ApproachSpeed <= 0f)
                {
                    if (traffic != null) traffic.WithdrawRequest(this); // 먼저 요청해 둔 것이 있으면 물린다
                    return 0f;
                }
                // 정지선 바로 앞 횡단보도에 사람이 있으면 교차로 차례를 요청하지 않고 기다린다
                // (차례를 받아 두고 서 있으면 다른 차들이 그 차를 기다리느라 못 간다)
                if (CrosswalkHoldsStopLine(SampleReference, dt))
                {
                    WaitingForCrosswalk = true;
                    // 횡단보도 때문에 서 있는 동안: 교차로 순서는 지키되 다른 차들이 이 차를 기다리지 않게 한다
                    // (순서를 물리면 사람이 다 건널 때마다 맨 뒤로 밀려 오래 못 가고, 순서를 쥐고 서 있으면 다른 차들이 못 간다)
                    if (traffic != null && RouteIndex + 1 < route.Count && graph.lanes[route[RouteIndex + 1]].kind == RoadLaneKind.Connector)
                        traffic.HoldForCrosswalk(this, graph.lanes[route[RouteIndex + 1]].intersection, route[RouteIndex + 1]);
                    return 0f;
                }
                if (!MayEnterIntersection(dt)) return 0f; // 순서가 아니거나 건너편에 자리가 없다
                releasedStopNode = lane.to;
                stopTimer = 0f;
            }
            else
            {
                limit = Mathf.Min(limit, Mathf.Sqrt(2f * braking * Mathf.Max(0f, remaining - 0.03f)));
            }
        }

        // 앞차: 앞차가 평소 감속으로 서더라도 간격을 두고 설 수 있는 속도까지만 낸다
        float gap, leadSpeed;
        if (traffic != null && traffic.FindLead(this, Speed * Speed / (2f * braking) + 10f, out gap, out leadSpeed))
        {
            float room = gap - settings.minGap;
            limit = Mathf.Min(limit, room > 0f ? Mathf.Sqrt(leadSpeed * leadSpeed + 2f * braking * room) : 0f);
        }
        else
        {
            gap = float.PositiveInfinity;
            leadSpeed = 0f;
        }

        // 횡단보도: 사람이 있으면 그 앞에서 서고, 앞차 때문에 횡단보도 위에서 서게 될 것 같으면 들어가지 않는다
        limit = ApplyCrosswalks(limit, SampleReference, gap, leadSpeed, dt);

        // 속도를 맞춰 도착해야 하는 자리 (예: 주차장으로 꺾기 직전): 거기 닿을 때 정해진 속도가 되도록 미리 줄인다
        if (HasApproachPoint)
        {
            float ahead = Vector2.Dot(ApproachPoint - RearAxle, Forward);
            limit = Mathf.Min(limit, Mathf.Sqrt(ApproachSpeed * ApproachSpeed + 2f * braking * Mathf.Max(0f, ahead - 0.05f)));
        }

        limit = ApplyObstacles(limit, dt);
        return Hold ? 0f : limit;
    }

    // 정지선에 서 있는 지금, 교차로에 들어가도 되는지 교통 관리에 묻는다
    private bool MayEnterIntersection(float dt)
    {
        if (traffic == null || RouteIndex + 1 >= route.Count) return true;

        int connector = route[RouteIndex + 1];
        RoadLane next = graph.lanes[connector];
        if (next.kind != RoadLaneKind.Connector) return true;

        int exitLane = RouteIndex + 2 < route.Count ? route[RouteIndex + 2] : -1;
        bool exitBlocked;
        if (traffic.TryEnter(this, next.intersection, connector, RouteIndex + 1, exitLane, out exitBlocked))
        {
            exitBlockedTime = 0f;
            return true;
        }

        // 가려는 쪽이 오래 막혀 있으면 다른 출구로 목적지를 바꾼다
        exitBlockedTime = exitBlocked ? exitBlockedTime + dt : 0f;
        if (settings.allowReroute && exitBlockedTime >= settings.rerouteWait && TryRerouteFromStopLine()) exitBlockedTime = 0f;
        return false;
    }

    // 뒷바퀴 축에서 경로를 따라 ahead만큼 앞선 자리의 위치, 방향, 굽은 정도(왼쪽으로 굽으면 +)
    private void ReferenceAt(float ahead, out Vector2 point, out Vector2 tangent, out float curvature)
    {
        const float Span = 0.65f; // 꺾인 선의 꼭짓점에서도 방향이 부드럽게 바뀌도록 앞뒤를 함께 본다
        Vector2 a = SampleReference(ahead - Span);
        point = SampleReference(ahead);
        Vector2 c = SampleReference(ahead + Span);

        Vector2 chord = c - a;
        tangent = chord.sqrMagnitude > 0.000001f ? chord / chord.magnitude : Forward;
        curvature = AngleBetween(point - a, c - point) / Span;
    }

    // 지금 차선의 시작점에서 s만큼 간 자리 (다음·이전 차선으로 이어지고, 경로의 양 끝 너머는 곧게 연장한다)
    private Vector2 SampleRoute(float s)
    {
        int index = RouteIndex;
        while (index < route.Count - 1 && s > graph.lanes[route[index]].length)
        {
            s -= graph.lanes[route[index]].length;
            index++;
        }
        while (index > 0 && s < 0f)
        {
            index--;
            s += graph.lanes[route[index]].length;
        }

        float length = graph.lanes[route[index]].length;
        Vector2 point, direction;
        graph.Sample(route[index], Mathf.Clamp(s, 0f, length), out point, out direction);
        if (s < 0f) return point + direction * s;
        if (s > length) return point + direction * (s - length);
        return point;
    }

    // 자전거 모델: 요청한 굽은 정도에 맞춰 앞바퀴를 꺾고(한계와 빠르기 제한), 뒷바퀴 축을 원호를 따라 옮긴다
    private void Drive(float curvature, float dt)
    {
        float wheelbase = Mathf.Max(0.1f, settings.wheelbase);
        float requested = Mathf.Atan(wheelbase * curvature) * Mathf.Rad2Deg;
        float steerLimit = Maneuvering ? settings.maneuverSteeringAngle : settings.maxSteeringAngle;
        requested = Mathf.Clamp(requested, -steerLimit, steerLimit);
        SteeringAngle = Mathf.MoveTowards(SteeringAngle, requested, (Maneuvering ? settings.maneuverSteeringRate : settings.steeringAngleRate) * dt);
        if (Mathf.Abs(Speed) < 0.000001f) return; // 서 있는 차는 돌지 않는다

        float distance = Speed * dt;
        float rotation = distance * Mathf.Tan(SteeringAngle * Mathf.Deg2Rad) / wheelbase; // 라디안
        float half = rotation * 0.5f;
        float chord = Mathf.Abs(half) < 0.00001f ? 1f : Mathf.Sin(half) / half;

        Vector2 rear = RearAxle + ForwardOf(Yaw + half * Mathf.Rad2Deg) * (distance * chord);
        Yaw += rotation * Mathf.Rad2Deg;
        Position = rear + ForwardOf(Yaw) * settings.rearAxleOffset;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    // a에서 b로 도는 각도 (라디안, 왼쪽이 +)
    private static float AngleBetween(Vector2 a, Vector2 b) => Mathf.Atan2(Cross(a, b), Vector2.Dot(a, b));

    private static Vector2 ForwardOf(float yawDegrees)
    {
        float r = yawDegrees * Mathf.Deg2Rad;
        return new Vector2(-Mathf.Sin(r), Mathf.Cos(r));
    }
}
