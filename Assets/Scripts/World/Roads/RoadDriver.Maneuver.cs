using System.Collections.Generic;
using UnityEngine;

// 차선 밖 움직임: 도로 지도의 차선이 아니라 그때그때 주어진 길(점들)을 따라간다.
// 주차장에 들어가 주차하고, 뒤로 빠져나오고, 도로로 다시 합류하는 데 쓴다.
// 이 동안에는 차선 기준의 교통 관리에서 빠지고, 다른 차들과는 서로 물리적으로 보고 피한다.
public partial class RoadDriver
{
    /// <summary>차선을 벗어나 주어진 길을 따라가는 중인지.</summary>
    public bool Maneuvering { get; private set; }
    /// <summary>주차되어 서 있는지 (true인 동안은 움직이지 않는다).</summary>
    public bool Parked;
    /// <summary>도로 지도의 차선 위에 있지 않은지 (차선 기준의 앞차 찾기, 교차로 순서에서 빠진다).</summary>
    public bool OffGraph => Maneuvering || Parked || PlayerControlled;
    /// <summary>직전에 시작한 차선 밖 움직임을 끝까지 마쳤는지.</summary>
    public bool ManeuverDone { get; private set; }
    /// <summary>사람과 다른 차만 보고, 건물 같은 고정된 물체는 보지 않는지 (주차장 안은 좁아서 고정물은 길을 만들 때 이미 피해 둔다).</summary>
    public bool IgnoreStaticObstacles => Maneuvering;
    /// <summary>지금 따라가는 차선 밖 길 (화면에 그려 확인하는 용도).</summary>
    public IReadOnlyList<Vector2> ManeuverPath => maneuverPath;

    /// <summary>따라가는 길의 끝까지 남은 거리 (차선 밖 움직임 중이 아니면 0).</summary>
    public float ManeuverRemaining => Maneuvering ? maneuverLength - maneuverDistance : 0f;

    /// <summary>따라가는 길 위에서 뒷바퀴 축보다 ahead만큼 앞선 자리 (차선 밖 움직임 중이 아니면 지금의 뒷바퀴 축 자리).</summary>
    public Vector2 ManeuverPointAhead(float ahead)
    {
        return Maneuvering ? SampleManeuver(maneuverDistance + ahead) : RearAxle;
    }

    /// <summary>이 자리에 닿을 때 ApproachSpeed가 되도록 미리 속도를 줄인다 (HasApproachPoint가 true일 때).</summary>
    public Vector2 ApproachPoint;
    public float ApproachSpeed;
    public bool HasApproachPoint;

    private readonly List<Vector2> maneuverPath = new List<Vector2>();
    private float maneuverLength;
    private float maneuverDistance;
    private bool maneuverReverse;
    private float maneuverSpeed;
    private bool maneuverStopAtEnd;

    /// <summary>
    /// 주어진 길(뒷바퀴 축이 지나갈 점들)을 따라가기 시작한다.
    /// reverse면 뒤로 간다 (길의 진행 방향이 차의 뒤쪽). stopAtEnd면 끝에서 완전히 선다.
    /// </summary>
    public void BeginManeuver(List<Vector2> path, bool reverse, float speed, bool stopAtEnd)
    {
        maneuverPath.Clear();
        maneuverPath.AddRange(path);
        maneuverLength = 0f;
        for (int i = 1; i < maneuverPath.Count; i++) maneuverLength += Vector2.Distance(maneuverPath[i - 1], maneuverPath[i]);
        maneuverDistance = 0f;
        maneuverReverse = reverse;
        maneuverSpeed = speed;
        maneuverStopAtEnd = stopAtEnd;

        Maneuvering = maneuverPath.Count >= 2 && maneuverLength > 0.01f;
        ManeuverDone = !Maneuvering;
        Abandoned = false; // 다시 움직이기 시작했다
        if (traffic != null) traffic.LeaveIntersections(this); // 차선을 벗어나므로 교차로 순서에서 빠진다
        Parked = false;
        Detouring = false;
        Reversing = false;
        BlockedByObstacle = false;
        WaitingAtStopLine = false;
        HasApproachPoint = false;
        detourPath.Clear();
        obstacleFree = float.PositiveInfinity;
        probeTimer = 0f;
    }

    /// <summary>플레이어가 직접 몰고 있는지 (true인 동안 운전 계산을 하지 않고, 다른 차들은 이 차를 피해 갈 물체로 본다).</summary>
    public bool PlayerControlled { get; private set; }
    /// <summary>차선 밖에 있다가 차선으로 돌아오는 중인지 (차선에 올라설 때까지 다른 차들과 서로 물리적으로 보고 피한다).</summary>
    public bool Rejoining { get; private set; }

    /// <summary>
    /// 플레이어가 탔다: 하던 움직임을 모두 그만두고, 기다리거나 차지하던 교차로 자리를 내놓는다.
    /// </summary>
    public void BeginPlayerControl()
    {
        PlayerControlled = true;
        Maneuvering = false;
        ManeuverDone = false;
        Parked = false;
        Abandoned = false;
        Detouring = false;
        Reversing = false;
        Rejoining = false;
        Hold = false;
        HasApproachPoint = false;
        HasSignalOverride = false;
        BlockedByObstacle = false;
        WaitingAtStopLine = false;
        maneuverPath.Clear();
        detourPath.Clear();
        Speed = 0f;
        SteeringAngle = 0f;
        if (traffic != null) traffic.LeaveIntersections(this);
    }

    /// <summary>플레이어가 내렸다는 것만 적는다 (이어서 BeginManeuver 등으로 다음 움직임을 정해 준다).</summary>
    public void ReleaseFromPlayer()
    {
        PlayerControlled = false;
        Speed = 0f;
    }

    /// <summary>플레이어가 모는 동안의 위치, 각도, 속도를 적어 둔다 (다른 차들이 이 차를 볼 수 있게).</summary>
    public void SetPose(Vector2 position, float yaw, float speed)
    {
        Position = position;
        Yaw = yaw;
        Speed = speed;
    }

    /// <summary>
    /// 플레이어가 내렸다: 도로 지도로 돌아와 lanes의 첫 차선 위 laneDistance 자리에서부터 다시 스스로 달린다.
    /// 차가 차선에서 옆으로 벗어나 있어도 되고, 그러면 천천히 차선으로 올라선다.
    /// </summary>
    public void ResumeOnLane(List<int> lanes, float laneDistance)
    {
        PlayerControlled = false;
        Speed = 0f;
        JoinLane(lanes, laneDistance);
        Rejoining = !Finished;
    }

    /// <summary>
    /// 플레이어가 내렸는데 스스로 달릴 수 없는 곳이다: 그 자리에 버려 둔다. 다른 차들은 이 차를 돌아서 간다.
    /// </summary>
    public void Abandon()
    {
        PlayerControlled = false;
        Maneuvering = false;
        Rejoining = false;
        Speed = 0f;
        Parked = true;
        Abandoned = true;
        if (traffic != null) traffic.LeaveIntersections(this);
    }

    /// <summary>
    /// 차선 밖 움직임을 마치고 도로 지도로 돌아온다: lanes의 첫 차선 위 laneDistance 자리에서 주행을 이어 간다.
    /// </summary>
    public void JoinLane(List<int> lanes, float laneDistance)
    {
        if (traffic != null) traffic.LeaveIntersections(this); // 경로가 새로 시작되므로 예전 교차로 기록을 지운다
        route.Clear();
        route.AddRange(lanes);
        RouteIndex = 0;
        LaneDistance = laneDistance;
        releasedStopNode = -1;
        stopTimer = 0f;
        Maneuvering = false;
        Parked = false;
        Abandoned = false;
        maneuverPath.Clear();
        obstacleFree = float.PositiveInfinity;
        probeTimer = 0f;
        blockedTime = 0f;
        honks = 0;
        Finished = route.Count == 0;
    }

    // 길 위에서 s만큼 간 자리 (양 끝 너머는 끝의 방향으로 곧게 연장한다)
    private Vector2 SampleManeuver(float s)
    {
        int last = maneuverPath.Count - 1;
        if (s <= 0f)
        {
            Vector2 d = maneuverPath[1] - maneuverPath[0];
            return maneuverPath[0] + (d.sqrMagnitude > 0.000001f ? d / d.magnitude : Vector2.up) * s;
        }
        for (int i = 1; i <= last; i++)
        {
            Vector2 delta = maneuverPath[i] - maneuverPath[i - 1];
            float segment = delta.magnitude;
            if (segment < 0.0001f) continue;
            if (s <= segment) return maneuverPath[i - 1] + delta * (s / segment);
            if (i == last) return maneuverPath[i] + delta / segment * (s - segment);
            s -= segment;
        }
        return maneuverPath[last];
    }

    private void StepManeuver(float dt)
    {
        clock += dt;

        // 길 위에서 뒷바퀴 축이 어디까지 왔는지
        Vector2 rear = RearAxle;
        float best = float.MaxValue, walked = 0f, found = maneuverDistance;
        for (int i = 1; i < maneuverPath.Count; i++)
        {
            Vector2 delta = maneuverPath[i] - maneuverPath[i - 1];
            float segment = delta.magnitude;
            if (segment < 0.0001f) continue;
            float along = Mathf.Clamp(Vector2.Dot(rear - maneuverPath[i - 1], delta / segment), 0f, segment);
            float sqr = (rear - (maneuverPath[i - 1] + delta / segment * along)).sqrMagnitude;
            if (sqr < best && walked + along >= maneuverDistance - 0.5f)
            {
                best = sqr;
                found = walked + along;
            }
            walked += segment;
        }
        maneuverDistance = Mathf.Max(maneuverDistance, found);
        float remaining = maneuverLength - maneuverDistance;

        // 기준: 길 위의 자리, 진행 방향, 굽은 정도
        const float Span = 0.4f;
        Vector2 a = SampleManeuver(maneuverDistance - Span);
        Vector2 point = SampleManeuver(maneuverDistance);
        Vector2 c = SampleManeuver(maneuverDistance + Span);
        Vector2 tangent = (c - a).sqrMagnitude > 0.000001f ? (c - a) / (c - a).magnitude : Forward;
        float bend = AngleBetween(point - a, c - point) / Span;
        ReferencePoint = point;

        // 진행 방향 기준으로 벗어난 거리와 어긋난 각도를 줄인다. 뒤로 갈 때는 차의 뒤쪽이 진행 방향이다
        Vector2 travel = maneuverReverse ? -Forward : Forward;
        float look = Mathf.Max(0.6f, settings.trackingDistance * 0.5f + Mathf.Abs(Speed) * settings.trackingTime);
        float lateralError = Cross(tangent, rear - point);
        float headingError = AngleBetween(tangent, travel);
        float curvature = bend - lateralError / (look * look) - 2f * settings.trackingDamping * headingError / look;

        // 속도: 굽은 곳에서는 천천히, 끝에서 서야 하면 미리 줄이고, 앞에 무언가 있으면 선다
        float braking = Mathf.Max(0.1f, settings.comfortBraking);
        float limit = maneuverSpeed;
        if (Mathf.Abs(bend) > 0.001f) limit = Mathf.Min(limit, Mathf.Max(0.8f, Mathf.Sqrt(settings.cornerAcceleration / Mathf.Abs(bend))));
        if (maneuverStopAtEnd) limit = Mathf.Min(limit, Mathf.Sqrt(2f * braking * Mathf.Max(0f, remaining - 0.02f)));
        limit = ApplyManeuverObstacles(limit, dt);
        // 주차장 드나드는 길이 도보를 지나는 곳(횡단보도)에서도 사람이 우선이다 (뒤로 갈 때는 보지 않는다: 주차칸 안에서만 물러난다)
        WaitingForCrosswalk = false;
        if (!maneuverReverse)
        {
            float from = maneuverDistance;
            limit = ApplyCrosswalks(limit, d => SampleManeuver(from + d), float.PositiveInfinity, 0f, dt);
        }
        if (Hold) limit = 0f;

        float target = maneuverReverse ? -limit : limit;
        float rate = Mathf.Abs(target) < Mathf.Abs(Speed) ? settings.maxBraking : settings.acceleration;
        Speed = Mathf.MoveTowards(Speed, target, rate * dt);

        // 뒤로 갈 때는 같은 쪽으로 굽은 길을 가려면 핸들을 반대로 꺾어야 한다
        Drive(maneuverReverse ? -curvature : curvature, dt);

        bool arrived = maneuverStopAtEnd ? remaining <= 0.06f && Mathf.Abs(Speed) < 0.05f : remaining <= 0.05f;
        if (arrived)
        {
            if (maneuverStopAtEnd) Speed = 0f;
            Maneuvering = false;
            ManeuverDone = true;
        }
    }

    // 길을 따라 차를 조금씩 앞에(뒤로 갈 때는 뒤에) 놓아 보며 사람이나 다른 차가 있는지 살핀다
    private float ApplyManeuverObstacles(float limit, float dt)
    {
        BlockedByObstacle = false;
        if (Sensor == null) return limit;

        obstacleFree -= Mathf.Abs(Speed) * dt;
        probeTimer -= dt;
        if (probeTimer <= 0f)
        {
            probeTimer = settings.probeInterval;
            float left = maneuverLength - maneuverDistance;
            float look = Speed * Speed / (2f * settings.comfortBraking) + settings.maneuverGap + 3f;
            // 좁은 곳에서 꺾을 때 차 모서리가 옆 차를 스치지 않도록, 도로에서보다 촘촘히 놓아 본다
            const float Spacing = ProbeSpacing * 0.5f;
            int count = Mathf.CeilToInt(look / Spacing);

            probeCenters.Clear();
            probeYaws.Clear();
            for (int k = 1; k <= count; k++)
            {
                // 길의 끝 너머는 살피지 않는다 (예: 주차칸 끝에서 맞은편 칸의 차를 장애물로 보면 안 된다)
                float ahead = Mathf.Min(k * Spacing, left);
                Vector2 rear = SampleManeuver(maneuverDistance + ahead);
                Vector2 travel = SampleManeuver(maneuverDistance + ahead + 0.4f) - rear;
                travel = travel.sqrMagnitude > 0.000001f ? travel / travel.magnitude : (maneuverReverse ? -Forward : Forward);
                Vector2 heading = maneuverReverse ? -travel : travel; // 차의 앞쪽
                probeCenters.Add(rear + heading * settings.rearAxleOffset);
                probeYaws.Add(Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg - 90f);
                if (ahead >= left) break;
            }

            RoadObstacle found;
            // 좁은 곳에서 꺾는 동안 모서리가 옆 차에 닿지 않도록, 도로에서의 여유(sideMargin)와 상관없이 넉넉히 둔다
            int index = Sensor.FirstBlockedPose(this, probeCenters, probeYaws, Mathf.Max(settings.sideMargin, 0.25f), Mathf.Max(settings.personMargin, 0.3f), true, out found);
            obstacleFree = index < 0 ? float.PositiveInfinity : index * Spacing;
            if (index >= 0) obstacle = found;
        }

        if (float.IsPositiveInfinity(obstacleFree)) return limit;

        float room = obstacleFree - settings.maneuverGap;
        BlockedByObstacle = room < 0.3f && Mathf.Abs(Speed) < 0.1f;
        return Mathf.Min(limit, room > 0f ? Mathf.Sqrt(2f * Mathf.Max(0.1f, settings.comfortBraking) * room) : 0f);
    }
}
