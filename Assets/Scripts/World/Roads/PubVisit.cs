using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>펍 주차장의 배치 (도로와 주차장 통로의 좌표).</summary>
public struct PubLotLayout
{
    public float enterX;      // 들어가는 통로의 x (도로에서 북쪽으로 올라간다)
    public float exitX;       // 나오는 통로의 x (북쪽에서 도로로 내려온다)
    public float laneSouthY;  // 주차장 아래쪽 통로의 y
    public float laneNorthY;  // 주차장 위쪽 통로의 y
    public float exitStopY;   // 나오는 통로의 정지선 y
    public float westLaneY;   // 도로의 서쪽으로 가는 차선 y
    public float eastLaneY;   // 도로의 동쪽으로 가는 차선 y
}

/// <summary>주차칸을 맡아 두고, 채우고, 비우는 창구 (게임에서는 PubParkingManager).</summary>
public interface IParkingLot
{
    /// <summary>
    /// 정한 통로(northLane이면 위쪽, 아니면 아래쪽)에서 들어가는 빈 칸 하나를 맡아 둔다. 그 통로 쪽에 빈 칸이 없으면 false.
    /// position = 칸의 중심, yaw = 주차했을 때 차가 향하는 각도.
    /// </summary>
    bool TryReserveOnLane(bool northLane, out int slot, out Vector2 position, out float yaw);
    void Occupy(int slot);
    void Release(int slot);
}

/// <summary>
/// 차 한 대의 펍 방문: 도로에서 주차장으로 꺾어 들어가 → 주차 → 뒤로 빠져나와 → 출구 정지선 → 도로에 합류.
/// 도로 주행은 RoadDriver가 하던 대로 하고, 여기서는 "언제 차선을 벗어날지"와 "주차장 안에서 따라갈 길"을 정해 준다.
/// 길은 통로의 모서리 점들을 둥글게 다듬어 만든다. 반대 차선을 가로지르거나 도로에 합류할 때는 오는 차가 없을 때까지 기다린다.
/// </summary>
public class PubVisit
{
    public enum Phase { Approaching, Entering, Parked, BackingOut, Leaving, WaitingToMerge, Merging, Done }

    public Phase State { get; private set; }

    /// <summary>펍에 들르지 않고 지나가기로 했다면 그 까닭 (들렀거나 아직 가는 중이면 null).</summary>
    public string SkippedReason { get; private set; }

    /// <summary>주차장 안에서의 속도.</summary>
    public float lotSpeed = 2.4f;
    /// <summary>뒤로 빠져나올 때의 속도.</summary>
    public float reverseSpeed = 1.5f;
    /// <summary>도로에 합류할 때의 속도.</summary>
    public float mergeSpeed = 3f;
    /// <summary>주차해 있는 시간(초)의 범위.</summary>
    public float parkTimeMin = 10f, parkTimeMax = 20f;

    private const float TurnLead = 1.7f;      // 통로 x의 이만큼 앞에서 꺾기 시작한다
    private const float CornerRadius = 1.4f;  // 주차장 안 모퉁이의 둥글기
    private const float MergeRadius = 2.6f;   // 도로에 합류할 때 도는 반경
    private const float ReplanAfter = 2f;     // 칸으로 가는 길에 이만큼(초) 서 있으면 다른 통로 쪽의 칸을 찾아본다
    private const int MaxEntering = 5;        // 주차장 안에서 칸으로 가는 중일 수 있는 차의 수
    // 들어가는 통로(도로에서 첫 주차장 통로까지)에 줄 설 수 있는 길이: 차 길이 + 간격 1칸씩 더한 값.
    // 길이 2.5칸 차로는 흘러갈 때 세 대, 서 있을 때 두 대 (이보다 많으면 뒤차가 도로에 걸친다)
    private const float CorridorRoomMoving = 11f;
    private const float CorridorRoomStopped = 10f;
    private const float BackOutRun = 2.2f;    // 뒤로 빠져나와 통로에 섰을 때, 칸에서 옆으로 떨어진 거리 (길이 2.5칸 차 기준)
    // 차 크기에 따라 늘어나는 거리: 길이 2.5칸, 폭 1.5칸인 차를 기준으로 맞춘 값에 더한다
    private float ExtraLength => Mathf.Max(0f, driver.HalfLength * 2f - 2.5f);
    private float BackOutDistance => BackOutRun + ExtraLength * 0.6f;
    // 긴 차는 크게 돌아야 앞부분이 건너편 차선으로 튀어나가지 않는다
    private float MergeTurnRadius => MergeRadius + ExtraLength * 2.2f;

    private readonly RoadDriver driver;
    private readonly RoadGraph graph;
    private readonly PubLotLayout layout;
    private readonly IParkingLot lot;
    private readonly System.Random random;

    private int slot = -1;
    private Vector2 slotPosition;
    private float slotYaw;
    private float slotLaneY;
    private float timer;
    private bool mergeLeft;
    private bool mergeChosen;
    private float stallTime; // 칸으로 가는 길에 서 있은 시간

    /// <summary>손님이 차에서 내려 펍에 가 있는 동안 true. 이 동안에는 주차 시간이 지나도 출차하지 않는다.</summary>
    public bool PassengerAway;

    /// <summary>가던 통로가 막혀서 다른 통로 쪽의 칸으로 바꾼 횟수.</summary>
    public int LaneSwitches { get; private set; }
    private bool setApproach;

    // 이 차가 곧 지나갈 자리들 (뒷바퀴 축 기준, 0.75칸 간격). 주차장 안에서 서로 길이 겹치는 차끼리 순서를 정하는 데 쓴다
    private const int ClaimCount = 7;
    private const float ClaimStep = 0.75f;
    private readonly Vector2[] claims = new Vector2[ClaimCount];
    private bool setHold;

    // 뒤로 빠져나오는 동안 이 차가 쓸어 지나가는 자리 (다른 차들은 이 자리에 들어오지 않고 앞에서 기다린다)
    private Vector2 zoneMin, zoneMax;

    // 같은 주차장을 드나드는 방문들 (서로의 움직임을 보고 양보한다)
    private static readonly Dictionary<IParkingLot, List<PubVisit>> visitsByLot = new Dictionary<IParkingLot, List<PubVisit>>();
    private readonly List<PubVisit> lotVisits;

    public PubVisit(RoadDriver roadDriver, RoadGraph roadGraph, PubLotLayout lotLayout, IParkingLot parkingLot, System.Random rng)
    {
        driver = roadDriver;
        graph = roadGraph;
        layout = lotLayout;
        lot = parkingLot;
        random = rng;
        State = Phase.Approaching;

        if (!visitsByLot.TryGetValue(lot, out lotVisits))
        {
            lotVisits = new List<PubVisit>();
            visitsByLot[lot] = lotVisits;
        }
        lotVisits.Add(this);
    }

    /// <summary>
    /// 주차장 안에 서 있는 차(예: 플레이어가 몰다 내린 차)를 출구로 내보낸다: corners(뒷바퀴 축이 지나갈 모서리 점들,
    /// 마지막 점은 출구 정지선 앞)를 따라간 뒤, 손님 차가 나갈 때와 똑같이 정지선에서 기다렸다가 도로에 합류한다.
    /// </summary>
    public static PubVisit LeaveLot(RoadDriver roadDriver, RoadGraph roadGraph, PubLotLayout lotLayout, IParkingLot parkingLot,
        System.Random rng, List<Vector2> corners)
    {
        PubVisit visit = new PubVisit(roadDriver, roadGraph, lotLayout, parkingLot, rng);
        visit.slotLaneY = corners[0].y; // 지금 있는 통로 (다른 차들이 통로의 붐비는 정도를 셀 때 쓴다)
        roadDriver.ReleaseFromPlayer();
        roadDriver.BeginManeuver(RoundCorners(corners, CornerRadius), false, visit.lotSpeed, true);
        visit.mergeChosen = false;
        visit.State = Phase.Leaving;
        return visit;
    }

    // 방문이 끝났다 (도로로 돌아갔거나, 그만뒀거나, 빈 칸이 없었다)
    private void Finish()
    {
        State = Phase.Done;
        lotVisits.Remove(this);
        if (setHold) driver.Hold = false;
        setHold = false;
        driver.HasSignalOverride = false;
        if (setApproach) driver.HasApproachPoint = false; // 꺾을 자리에 맞춰 속도를 줄이던 것을 푼다
        setApproach = false;
    }

    // 깜빡이를 직접 켠다 (꺾기 전에 미리 알리는 용도)
    private void Signal(bool left)
    {
        driver.SignalOverride = left ? RoadTurn.Left : RoadTurn.Right;
        driver.HasSignalOverride = true;
    }

    /// <summary>방문을 그만둔다 (차가 사라질 때 부른다). 맡아 둔 칸을 돌려준다.</summary>
    public void Cancel()
    {
        if (slot >= 0) lot.Release(slot);
        slot = -1;
        Finish();
    }

    /// <summary>매 물리 프레임, 운전자의 Step보다 먼저 부른다.</summary>
    public void Step(float dt)
    {
        for (int i = 0; i < ClaimCount; i++) claims[i] = driver.ManeuverPointAhead(i * ClaimStep);
        UpdateHold();
        switch (State)
        {
            case Phase.Approaching:
                Approach();
                break;

            case Phase.Entering:
                if (!driver.ManeuverDone)
                {
                    // 주차장 통로로 꺾기 직전에 그 통로를 한 번 살핀다: 내 칸까지 가는 길에 서 있는 차가 있고
                    // 다른 통로는 비어 있으면, 기다리지 않고 바로 그쪽 칸으로 바꾼다
                    // (다른 통로가 새 칸까지 비어 있는지는 TrySwitchLane에서 칸을 고른 뒤 본다)
                    if (LaneSwitches == 0 && IsNearLaneTurn() && IsLaneStretchBlocked(slotLaneY, slotPosition.x))
                        TrySwitchLane(true);

                    // 그래도 길이 막혀 서 있게 되면(ReplanAfter초) 다른 통로 쪽의 칸으로 바꿔 본다.
                    // 단, 들어가는 통로에서 바로 앞차 뒤에 줄 서 있는 것이면 바꿔도 소용이 없으므로(같은 통로를 지나야 한다) 그대로 기다린다
                    stallTime = Mathf.Abs(driver.Speed) < 0.15f ? stallTime + dt : 0f;
                    if (stallTime >= ReplanAfter)
                    {
                        stallTime = 0f;
                        if (LaneSwitches < 2 && !QueuedBehindInCorridor())
                            TrySwitchLane(true);
                    }
                    break;
                }
                // 칸에 정확히 맞춘다 (따라온 길의 끝이 칸 중심이므로 아주 조금만 움직인다)
                driver.Position = slotPosition;
                driver.Yaw = slotYaw;
                driver.Parked = true;
                lot.Occupy(slot);
                timer = parkTimeMin + (float)random.NextDouble() * (parkTimeMax - parkTimeMin);
                State = Phase.Parked;
                break;

            case Phase.Parked:
                timer -= dt;
                if (timer <= 0f && !PassengerAway && CanBackOut()) BeginBackOut();
                break;

            case Phase.BackingOut:
                if (!driver.ManeuverDone) break;
                lot.Release(slot); // 칸이 실제로 비었다
                slot = -1;
                BeginLeave();
                break;

            case Phase.Leaving:
                // 출구 정지선이 가까워지면 나갈 방향을 정하고 깜빡이를 켠다. 한 번 정하면 바꾸지 않는다
                if (!mergeChosen && driver.Maneuvering && driver.ManeuverRemaining < 7f) ChooseMergeDirection();
                if (!driver.ManeuverDone) break;
                driver.Parked = true; // 정지선에 서서 기다린다
                if (!mergeChosen) ChooseMergeDirection();
                timer = 0.5f;
                State = Phase.WaitingToMerge;
                break;

            case Phase.WaitingToMerge:
                timer -= dt;
                // 한 번 켠 깜빡이의 방향으로만 나간다: 그쪽에 오는 차가 없을 때까지 기다린다
                if (timer <= 0f && IsMergeClear()) BeginMerge();
                break;

            case Phase.Merging:
                if (driver.ManeuverDone) JoinRoad();
                break;
        }
    }

    // 도로를 달리는 동안: 주차장 입구가 가까워지면 칸을 맡아 두고, 꺾을 자리에 맞춰 속도를 줄였다가 차선을 벗어난다
    private void Approach()
    {
        if (driver.Finished)
        {
            Cancel();
            return;
        }
        if (driver.OffGraph) return;

        Vector2 rear = driver.RearAxle, forward = driver.Forward;
        bool fromEast = forward.x < -0.7f && Mathf.Abs(rear.y - layout.westLaneY) < 1.2f
            && rear.x > layout.enterX + 1f && rear.x < layout.enterX + 14f;      // 서쪽으로 가다가 오른쪽으로 꺾어 들어간다
        bool fromWest = forward.x > 0.7f && Mathf.Abs(rear.y - layout.eastLaneY) < 1f
            && rear.x < layout.enterX - 1f && rear.x > layout.enterX - 16f;      // 동쪽으로 가다가 반대 차선을 가로질러 들어간다

        if (!fromEast && !fromWest)
        {
            if (setApproach)
            {
                driver.HasApproachPoint = false;
                driver.HasSignalOverride = false;
            }
            setApproach = false;
            return;
        }

        if (slot < 0)
        {
            // 덜 붐비는 통로 쪽의 칸을 먼저 찾고, 없으면 다른 쪽에서 찾는다
            bool northLane = LaneLoad(layout.laneNorthY) < LaneLoad(layout.laneSouthY);
            if (!lot.TryReserveOnLane(northLane, out slot, out slotPosition, out slotYaw))
            {
                northLane = !northLane;
                if (!lot.TryReserveOnLane(northLane, out slot, out slotPosition, out slotYaw)) slot = -1;
            }
            if (slot < 0)
            {
                // 빈 칸이 없다: 그냥 지나간다
                slot = -1;
                driver.HasApproachPoint = false;
                SkippedReason = "빈 주차칸이 없음";
                Finish();
                return;
            }
            slotLaneY = northLane ? layout.laneNorthY : layout.laneSouthY;
        }

        Vector2 turnPoint = fromEast
            ? new Vector2(layout.enterX + TurnLead, layout.westLaneY)
            : new Vector2(layout.enterX - TurnLead, layout.eastLaneY);
        // 들어가는 통로 어귀가 막혀 있으면 들어가지 않는다 (도로 위에 걸쳐 서게 되므로)
        bool entryBlocked = IsEntryBlocked();
        bool oncomingClear = fromEast || IsZoneClear(true, layout.westLaneY, layout.enterX, 16f); // 가로지를 반대 차선에 오는 차가 없는지

        // 꺾을 자리에 천천히 닿도록 한다. 반대 차선에 오는 차가 있으면 그 자리에 서서 기다린다
        driver.ApproachPoint = turnPoint;
        driver.ApproachSpeed = oncomingClear ? 1.8f : 0f;
        driver.HasApproachPoint = true;
        setApproach = true;
        // 꺾을 자리가 가까워지면 깜빡이를 켠다: 서쪽에서 온 차는 왼쪽, 동쪽에서 온 차는 오른쪽으로 꺾어 들어간다.
        // 너무 일찍 켜면 그 전의 교차로에서 도는 것으로 보이므로 가까워진 뒤에만 켠다
        if (Vector2.Dot(turnPoint - rear, forward) < 8f) Signal(fromWest);
        else driver.HasSignalOverride = false;

        if (Vector2.Dot(turnPoint - rear, forward) > 0.15f) return; // 아직 꺾을 자리가 아니다

        if (entryBlocked)
        {
            // 통로가 막혀 있는데 도로 위에 서서 기다리면 뒤차들까지 막힌다: 이번에는 들르지 않고 지나간다
            SkippedReason = "주차장 통로 어귀가 막혀 있음";
            Cancel();
        }
        else if (oncomingClear)
        {
            BeginEnter(rear, forward);
        }
        // 반대 차선에 오는 차가 있으면 꺾을 자리에 서서 기다린다 (ApproachSpeed가 0이라 그 자리에 선다)
    }

    // 지금 들어가면 도로 위에 걸쳐 서게 될 수 있는지: 들어가는 통로에 이미 차가 여럿 있거나, 주차장 안에 칸으로 가는 차가 너무 많을 때.
    // 통로는 차 두세 대 길이라서, 앞차들이 통로 안에서 멈추면 뒤차는 도로를 벗어나지 못한다
    private bool IsEntryBlocked()
    {
        int entering = 0;
        float queued = driver.HalfLength * 2f + 1f; // 나까지 줄을 선 길이
        bool corridorStopped = false;
        foreach (PubVisit other in lotVisits)
        {
            if (other == this || other.State != Phase.Entering) continue;
            entering++;
            // 들어가는 통로의 아래쪽 구간(도로에서 첫 번째 주차장 통로까지)에 아직 있는 차만 센다.
            // 그 위로 올라간 차는 멈춰 서더라도 뒤에 자리가 남는다
            Vector2 position = other.driver.Position;
            if (position.x > layout.enterX - 1.5f && position.y < layout.laneSouthY + 1.5f)
            {
                queued += other.driver.HalfLength * 2f + 1f;
                if (Mathf.Abs(other.driver.Speed) < 0.5f) corridorStopped = true;
            }
        }
        // 통로의 차들이 서 있으면 짧은 줄로도 뒤가 도로까지 닿는다. 흘러가고 있으면 조금 더 들어가도 괜찮다
        if (queued > (corridorStopped ? CorridorRoomStopped : CorridorRoomMoving)) return true;
        return entering >= MaxEntering;
    }

    // 이 통로를 쓰고 있는 다른 차의 수 (칸으로 가는 차, 뒤로 빠져나오는 차, 나가려고 통로를 지나는 차)
    private int LaneLoad(float laneY)
    {
        int load = 0;
        foreach (PubVisit other in lotVisits)
        {
            if (other == this || Mathf.Abs(other.slotLaneY - laneY) > 0.1f) continue;
            if (other.State == Phase.Entering && other.slot >= 0) load++;
            else if (other.State == Phase.BackingOut) load++;
            else if (other.State == Phase.Leaving && other.driver.Position.x > layout.exitX + 1.5f) load++; // 아직 그 통로 위에 있다
        }
        return load;
    }

    /// <summary>
    /// 가던 통로가 막혀 있을 때, 덜 붐비는 다른 통로 쪽의 빈 칸으로 목적지를 바꾼다.
    /// 아직 들어가는 통로를 올라가는 중이고(주차장 통로로 꺾기 전), 바꿀 통로가 앞쪽에 있을 때만 할 수 있다.
    /// </summary>
    private float OtherLaneY()
    {
        return Mathf.Abs(slotLaneY - layout.laneSouthY) < 0.1f ? layout.laneNorthY : layout.laneSouthY;
    }

    // 들어가는 통로를 올라가는 중이고, 내 칸 쪽 통로로 꺾기 시작하기 조금 전인지 (이때가 통로를 바꿀 수 있는 마지막 기회다)
    private bool IsNearLaneTurn()
    {
        Vector2 rear = driver.RearAxle;
        return rear.x > layout.enterX - 1.2f && driver.Forward.y > 0.8f
            && rear.y > slotLaneY - 6f && rear.y < slotLaneY - CornerRadius - 0.3f;
    }

    // 들어가는 통로에서 바로 앞에 다른 차가 서 있는지 (그 차 뒤에 줄을 선 것이다)
    private bool QueuedBehindInCorridor()
    {
        Vector2 me = driver.Position;
        foreach (PubVisit other in lotVisits)
        {
            if (other == this || (other.State != Phase.Entering && other.State != Phase.Leaving)) continue;
            Vector2 p = other.driver.Position;
            if (Mathf.Abs(p.x - layout.enterX) < 1f && p.y > me.y && p.y < me.y + driver.HalfLength + other.driver.HalfLength + 2.5f)
                return true;
        }
        return false;
    }

    // 이 통로에서, 들어가는 통로 쪽 끝부터 toX까지 가는 길에 서 있는 차(또는 뒤로 빠져나오는 차)가 있는지
    private bool IsLaneStretchBlocked(float laneY, float toX)
    {
        foreach (PubVisit other in lotVisits)
        {
            if (other == this) continue;
            if (other.State != Phase.Entering && other.State != Phase.Leaving && other.State != Phase.BackingOut) continue;

            Vector2 position = other.driver.Position;
            if (Mathf.Abs(position.y - laneY) > 2.2f || position.x > layout.enterX - 0.5f || position.x < toX - 1.5f) continue;
            if (other.State == Phase.BackingOut || Mathf.Abs(other.driver.Speed) < 0.3f) return true;
        }
        return false;
    }

    private void TrySwitchLane(bool evenIfNotQuieter)
    {
        Vector2 rear = driver.RearAxle;
        if (rear.x < layout.enterX - 1.2f || driver.Forward.y < 0.8f) return; // 이미 통로로 꺾었거나, 아직 도로에서 꺾어 들어오는 중

        bool toNorth = Mathf.Abs(slotLaneY - layout.laneSouthY) < 0.1f;
        float newLaneY = toNorth ? layout.laneNorthY : layout.laneSouthY;
        if (newLaneY < rear.y + 2.5f) return;                    // 그 통로를 이미 지나쳤다 (또는 꺾을 거리가 모자라다)
        if (!evenIfNotQuieter && LaneLoad(newLaneY) >= LaneLoad(slotLaneY)) return; // 그쪽이 더 한가하지 않다

        int newSlot;
        Vector2 newPosition;
        float newYaw;
        if (!lot.TryReserveOnLane(toNorth, out newSlot, out newPosition, out newYaw)) return; // 그쪽에 빈 칸이 없다
        // 그쪽 통로도 새 칸까지 가는 길이 막혀 있으면 바꾸지 않는다 (새 칸 너머가 막힌 것은 상관없다)
        if (IsLaneStretchBlocked(newLaneY, newPosition.x))
        {
            lot.Release(newSlot);
            return;
        }

        lot.Release(slot); // 가려던 칸은 돌려준다
        slot = newSlot;
        slotPosition = newPosition;
        slotYaw = newYaw;
        slotLaneY = newLaneY;
        LaneSwitches++;

        List<Vector2> corners = new List<Vector2>
        {
            rear,
            new Vector2(layout.enterX, slotLaneY),
            new Vector2(slotPosition.x, slotLaneY),
            slotPosition - SlotForward() * driver.RearAxleOffset,
        };
        driver.BeginManeuver(RoundCorners(corners, CornerRadius), false, lotSpeed, true);
    }

    private Vector2 SlotForward()
    {
        float r = slotYaw * Mathf.Deg2Rad;
        return new Vector2(-Mathf.Sin(r), Mathf.Cos(r));
    }

    // 도로 → 들어가는 통로 → 주차장 통로 → 칸
    private void BeginEnter(Vector2 rear, Vector2 forward)
    {
        // 지금 가던 방향 그대로 가다가 통로의 x에서 북쪽으로 꺾는다
        float roadY = Mathf.Abs(forward.x) > 0.2f ? rear.y + forward.y * ((layout.enterX - rear.x) / forward.x) : rear.y;
        List<Vector2> corners = new List<Vector2>
        {
            rear,
            new Vector2(layout.enterX, roadY),
            new Vector2(layout.enterX, slotLaneY),
            new Vector2(slotPosition.x, slotLaneY),
            slotPosition - SlotForward() * driver.RearAxleOffset, // 차 중심이 칸 중심에 오도록 (길은 뒷바퀴 축 기준)
        };
        driver.BeginManeuver(RoundCorners(corners, CornerRadius), false, lotSpeed, true);
        driver.HasSignalOverride = false; // 이제부터는 따라가는 길이 꺾이는 방향대로 켜진다
        State = Phase.Entering;
    }

    // 칸에서 뒤로 빠져나와 통로에 선다 (들어올 때의 마지막 굽은 길을 거꾸로 간다). 끝나면 차 앞이 출구 쪽을 향한다
    private void BeginBackOut()
    {
        driver.Parked = false;
        ComputeBackOutZone();
        List<Vector2> corners = new List<Vector2>
        {
            driver.RearAxle,
            new Vector2(slotPosition.x, slotLaneY),
            new Vector2(slotPosition.x + BackOutDistance, slotLaneY),
        };
        driver.BeginManeuver(RoundCorners(corners, CornerRadius), true, reverseSpeed, true);
        driver.HasSignalOverride = false;
        State = Phase.BackingOut;
    }

    // 뒤로 빠져나올 때 쓸어 지나가는 자리: 내 칸에서 통로까지, 그리고 통로에서 꼬리가 도는 쪽으로 조금 더
    private void ComputeBackOutZone()
    {
        // 길이 2.5, 폭 1.5인 차 기준: 칸 옆 0.9, 칸 앞뒤 1.4, 통로 위아래 1.2, 꼬리 쪽 0.7
        float side = driver.HalfWidth + 0.15f, end = driver.HalfLength + 0.15f, lane = driver.HalfWidth + 0.45f;
        float tail = driver.RearOverhang + 0.25f;
        zoneMin = new Vector2(slotPosition.x - side, Mathf.Min(slotLaneY - lane, slotPosition.y - end));
        zoneMax = new Vector2(slotPosition.x + BackOutDistance + tail, Mathf.Max(slotLaneY + lane, slotPosition.y + end));
    }

    private bool InZone(Vector2 point, float pad)
    {
        return point.x > zoneMin.x - pad && point.x < zoneMax.x + pad && point.y > zoneMin.y - pad && point.y < zoneMax.y + pad;
    }

    private bool IsLotTraveler => State == Phase.Entering || State == Phase.Leaving;

    /// <summary>
    /// 지금 뒤로 빠져나와도 되는지: 내가 쓸어 지나갈 자리에 다른 차가 없고, 곧 들어올 차도 없고,
    /// 옆 칸에서 동시에 빠져나오는 차도 없어야 한다. (서로 길을 막고 서는 일을 막는다)
    /// </summary>
    private bool CanBackOut()
    {
        ComputeBackOutZone();
        foreach (PubVisit other in lotVisits)
        {
            if (other == this) continue;

            if (other.State == Phase.BackingOut)
            {
                bool apart = other.zoneMin.x > zoneMax.x + 0.3f || other.zoneMax.x < zoneMin.x - 0.3f
                    || other.zoneMin.y > zoneMax.y + 0.3f || other.zoneMax.y < zoneMin.y - 0.3f;
                if (!apart) return false;
            }
            else if (other.IsLotTraveler)
            {
                if (InZone(other.driver.Position, other.driver.HalfLength + 0.35f)) return false;
                for (float ahead = 0f; ahead <= 7f + other.ExtraLength; ahead += 0.5f)
                    if (InZone(other.driver.ManeuverPointAhead(ahead), 1f)) return false;
            }
        }
        return true;
    }

    // 주차장 안을 지나가는 동안: 앞에서 뒤로 빠져나오는 차가 있으면 그 차가 쓸어 지나갈 자리 앞에서 기다린다
    private void UpdateHold()
    {
        bool hold = false;
        // 도로에서 막 꺾어 들어오는 차는 여기서 세우지 않는다: 차 뒤쪽이 도로를 벗어날 때까지는 계속 가야 한다
        // (앞차와의 간격은 앞을 살피는 것으로 지켜진다)
        bool stillOnRoad = State == Phase.Entering && driver.Position.y < layout.westLaneY + 3.2f;
        if (IsLotTraveler && !stillOnRoad)
        {
            hold = YieldToExitCorridor() || YieldToNeighborTurningIn() || YieldToWestSlotEntry();
            foreach (PubVisit other in lotVisits)
            {
                if (other == this || other.State != Phase.BackingOut) continue;
                if (other.InZone(driver.Position, 1.3f)) continue; // 이미 그 자리 안이면 서지 말고 빠져나간다

                for (float ahead = 0f; ahead <= 3.6f + ExtraLength && !hold; ahead += 0.4f)
                    hold = other.InZone(driver.ManeuverPointAhead(ahead), driver.HalfWidth + 0.15f);
                if (hold) break;
            }

            // 주차장 안을 지나가는 다른 차와 곧 지나갈 자리가 겹치면, 그 자리에 늦게 닿는 쪽이 기다린다
            // (통로가 만나는 곳에서 옆구리를 스치거나, 앞차 꼬리에 바짝 붙는 일을 막는다)
            foreach (PubVisit other in lotVisits)
            {
                if (hold) break;
                if (other == this || !(other.IsLotTraveler || other.State == Phase.WaitingToMerge)) continue;

                // 같은 방향으로 내 앞을 가는 차는 여기서 따지지 않는다: 앞을 살피는 것만으로 간격이 지켜지고,
                // 그래야 통로에 줄을 설 때 촘촘히 붙어 설 수 있다. 여기서는 길이 옆에서 만나는 차만 본다
                Vector2 toOther = other.driver.Position - driver.Position;
                if (Vector2.Dot(driver.Forward, other.driver.Forward) > 0.9f && Vector2.Dot(toOther, driver.Forward) > 0f
                    && Mathf.Abs(driver.Forward.x * toOther.y - driver.Forward.y * toOther.x) < 1f) continue;

                float near = driver.HalfWidth + other.driver.HalfWidth + 0.4f; // 폭 1.5인 차끼리는 1.9
                float best = near * near;
                int mine = -1, theirs = -1;
                for (int i = 1; i < ClaimCount; i++)
                {
                    for (int k = 0; k < ClaimCount; k++)
                    {
                        float sqr = (claims[i] - other.claims[k]).sqrMagnitude;
                        if (sqr >= best) continue;
                        best = sqr;
                        mine = i;
                        theirs = k;
                    }
                }
                if (mine >= 0 && (mine > theirs || (mine == theirs && driver.Id > other.driver.Id))) hold = true;
            }
        }

        if (hold || setHold) driver.Hold = hold;
        setHold = hold;
    }

    /// <summary>
    /// 출구 통로 바로 옆 칸(서쪽 끝 칸)으로 들어가는 차는 꺾어 드는 동안 차 앞이 출구 통로 쪽으로 휜다.
    /// 출구 통로를 따라 내려오는 차가 내 통로 근처에 있으면, 꺾기 전에 기다린다 (서로 길을 막고 서는 일을 막는다).
    /// </summary>
    private bool YieldToExitCorridor()
    {
        if (State != Phase.Entering || slot < 0) return false;
        float reach = driver.HalfLength + driver.HalfWidth + 0.6f; // 꺾을 때 차 앞이 칸에서 옆으로 휘어 나가는 거리
        if (slotPosition.x - layout.exitX > reach + 1.6f) return false;              // 출구 통로에서 먼 칸
        if (Mathf.Abs(driver.RearAxle.y - slotLaneY) > 1.5f) return false;           // 아직 칸의 통로에 오지 않았다
        if (TurningIn) return false;                                                 // 이미 칸으로 꺾고 있다 (멈추지 말고 들어간다)

        foreach (PubVisit other in lotVisits)
        {
            if (other == this || other.State != Phase.Leaving) continue;
            Vector2 p = other.driver.Position;
            // 출구 통로 위에서 내 통로 위쪽(아직 내려오는 중)이나 내 통로 근처에 있는 차
            if (Mathf.Abs(p.x - layout.exitX) < 1f && p.y > slotLaneY - 3f && p.y < slotLaneY + 8f) return true;
        }
        return false;
    }

    // 칸으로 꺾기 시작했는지: 칸 앞 모퉁이의 둥근 길(CornerRadius)에 들어섰다
    private bool TurningIn => driver.RearAxle.x < slotPosition.x + CornerRadius + 0.2f;

    /// <summary>
    /// 출구 통로를 내려가는 차: 바로 옆(서쪽 끝) 칸으로 꺾어 들어가는 중인 차가 있으면, 그 차가 다 들어갈 때까지
    /// 통로 위쪽에서 기다린다 (꺾는 차의 앞이 출구 통로 쪽으로 휜다).
    /// </summary>
    private bool YieldToWestSlotEntry()
    {
        if (State != Phase.Leaving || Mathf.Abs(driver.Position.x - layout.exitX) > 1f) return false;
        foreach (PubVisit other in lotVisits)
        {
            if (other == this || other.State != Phase.Entering || other.slot < 0) continue;
            float reach = other.driver.HalfLength + other.driver.HalfWidth + 0.6f;
            if (other.slotPosition.x - layout.exitX > reach + 1.6f) continue;        // 출구 통로에서 먼 칸
            // 이미 칸으로 꺾기 시작했고(서 있지 않은) 아직 다 들어가지 않은 차만 본다
            Vector2 p = other.driver.Position;
            float high = Mathf.Max(other.slotLaneY, other.slotPosition.y);
            bool turning = other.TurningIn && !other.driver.Hold
                && Mathf.Abs(other.driver.RearAxle.y - other.slotLaneY) < 2.5f && Mathf.Abs(p.y - other.slotPosition.y) > 0.6f;
            if (!turning) continue;
            // 내 앞 범퍼가 아직 그 차가 꺾는 자리보다 위에 있을 때만 기다린다 (이미 내려와 있으면 그대로 빠져나간다)
            float myFront = driver.Position.y - driver.HalfLength;
            if (myFront > high + 0.3f && myFront < high + 7f) return true;
        }
        return false;
    }

    /// <summary>
    /// 옆 칸으로 꺾어 들어가는 중인 차가 아직 통로와 칸 사이에 있으면, 내 칸으로 꺾기 전에 기다린다
    /// (긴 차는 꺾을 때 앞이 옆 칸 쪽으로 휘어 옆 칸에 들어가는 차와 스친다).
    /// </summary>
    private bool YieldToNeighborTurningIn()
    {
        if (State != Phase.Entering || slot < 0) return false;
        if (Mathf.Abs(driver.RearAxle.y - slotLaneY) > 1.5f) return false; // 아직 칸의 통로에 오지 않았다
        if (TurningIn) return false;                                       // 이미 칸으로 꺾고 있다

        float low = Mathf.Min(slotLaneY, slotPosition.y), high = Mathf.Max(slotLaneY, slotPosition.y);
        foreach (PubVisit other in lotVisits)
        {
            if (other == this || other.State != Phase.Entering || other.slot < 0) continue;
            Vector2 p = other.driver.Position;
            if (Mathf.Abs(other.slotPosition.y - slotPosition.y) > 0.5f) continue;   // 다른 줄의 칸
            if (Mathf.Abs(other.slotPosition.x - slotPosition.x) > 3.5f) continue;   // 바로 옆 칸이 아니다
            if (Mathf.Abs(p.x - other.slotPosition.x) < 1.2f && p.y > low + 0.8f && p.y < high - 0.8f) return true;
        }
        return false;
    }

    // 통로를 따라 나오는 통로로 가서, 정지선에 앞 범퍼를 맞춰 선다
    private void BeginLeave()
    {
        List<Vector2> corners = new List<Vector2>
        {
            driver.RearAxle,
            new Vector2(layout.exitX, slotLaneY),
            new Vector2(layout.exitX, layout.exitStopY + driver.FrontFromAxle),
        };
        driver.BeginManeuver(RoundCorners(corners, CornerRadius), false, lotSpeed, true);
        mergeChosen = false;
        State = Phase.Leaving;
    }

    // 도로에 나가서 갈 방향을 정하고 깜빡이를 켠다. 지금 한쪽만 비어 있으면 그쪽으로, 아니면 아무 쪽으로나
    private void ChooseMergeDirection()
    {
        mergeLeft = true;
        bool leftClear = IsMergeClear();
        mergeLeft = false;
        bool rightClear = IsMergeClear();

        mergeLeft = leftClear != rightClear ? leftClear : random.NextDouble() < 0.5;
        mergeChosen = true;
        Signal(mergeLeft);
    }

    // 합류하려는 차선(왼쪽으로 나갈 때는 가로지르는 차선까지)에 오는 차가 없는지
    private bool IsMergeClear()
    {
        // 서 있다가 출발해서 차선에 올라서기까지 몇 초가 걸리므로, 그동안 달려올 수 있는 거리만큼 멀리 살핀다
        // 정지선에서 차선까지 내려가는 거리가 길수록 오래 걸리므로 그만큼 더 멀리 본다 (정지선이 도로에서 1.5칸일 때 22, 32칸)
        float extra = Mathf.Max(0f, layout.exitStopY - layout.westLaneY - 2.75f) * 3f;
        if (!mergeLeft) return IsZoneClear(true, layout.westLaneY, layout.exitX - MergeTurnRadius, 22f + extra);
        return IsZoneClear(true, layout.westLaneY, layout.exitX, 22f + extra) && IsZoneClear(false, layout.eastLaneY, layout.exitX + MergeTurnRadius, 32f + extra);
    }

    private void BeginMerge()
    {
        driver.Parked = false;
        float laneY = mergeLeft ? layout.eastLaneY : layout.westLaneY;
        // 오른쪽(서쪽)으로 도는 긴 차는 도는 동안 앞 모서리가 건너편 차선(동쪽으로 가는 줄)으로 처진다.
        // 차선 중앙보다 조금 위(바깥쪽)를 겨냥해 돌고, 차선에 올라선 뒤 중앙으로 맞춘다
        if (!mergeLeft) laneY += ExtraLength * 0.5f;
        float side = mergeLeft ? 1f : -1f; // 왼쪽으로 돌면 동쪽(+x)으로, 오른쪽으로 돌면 서쪽(-x)으로 간다
        List<Vector2> corners = new List<Vector2>
        {
            driver.RearAxle,
            new Vector2(layout.exitX, laneY),
            new Vector2(layout.exitX + side * 5f, laneY),
        };
        driver.BeginManeuver(RoundCorners(corners, MergeTurnRadius), false, mergeSpeed, false);
        State = Phase.Merging;
    }

    // 합류를 마쳤다: 지금 올라선 차선에서부터 도로 지도 주행으로 돌아가, 아무 출구로나 나간다
    private void JoinRoad()
    {
        Finish();
        List<int> route = new List<int>();
        int lane;
        float distance, lateral;
        if (graph.TryFindNearestLane(driver.RearAxle, driver.Forward, 2.5f, out lane, out distance, out lateral))
        {
            route.Add(lane);
            int end = graph.lanes[lane].to;
            if (graph.nodes[end].kind != RoadNodeKind.Exit)
            {
                // 차선 끝이 교차로면 거기서 갈 수 있는 출구 중 하나를 고른다
                List<int> exits = graph.NodesOfKind(RoadNodeKind.Exit);
                List<int> rest = new List<int>();
                int first = random.Next(Mathf.Max(1, exits.Count));
                for (int i = 0; i < exits.Count; i++)
                {
                    if (!RoadRoutePlanner.FindRoute(graph, end, exits[(first + i) % exits.Count], rest)) continue;
                    route.AddRange(rest);
                    break;
                }
            }
        }
        driver.JoinLane(route, distance); // 차선을 못 찾았으면 경로가 비어서 그대로 끝난다
    }

    /// <summary>
    /// 한 방향 차선(y = laneY)의 x 자리 근처에 차가 있거나, 그 자리로 다가오는 차가 있는지 확인한다. 없으면 true.
    /// approach = 다가오는 차를 살피는 거리 (그 자리를 지나가는 데 오래 걸릴수록 멀리 봐야 한다).
    /// </summary>
    private bool IsZoneClear(bool westbound, float laneY, float x, float approach)
    {
        // 그 자리를 지나는 차선과, 차선 위에서 그 자리의 위치
        int crossLane;
        float crossStation, lateral;
        bool haveLane = graph.TryFindNearestLane(new Vector2(x, laneY), westbound ? new Vector2(-1f, 0f) : new Vector2(1f, 0f),
            1f, out crossLane, out crossStation, out lateral);

        foreach (RoadDriver other in graph.Traffic.Drivers)
        {
            if (other == driver || other.Finished || other.Parked) continue;

            // 이미 그 자리를 지나간 차와의 거리: 긴 차는 합류한 뒤 앞차 뒤에 설 자리가 더 필요하다 (길이 2.5칸 차는 6칸)
            float pastNeeded = 6f + ExtraLength * 1.5f;

            // 도로를 달리는 차: 가려는 경로가 그 자리를 지나는지로 판단한다
            // (교차로 안에서 돌고 있는 차는 아직 그 차선 방향을 보고 있지 않아도, 곧 그 자리로 온다)
            if (haveLane && !other.OffGraph)
            {
                IReadOnlyList<int> route = other.Route;
                float toGo = -(other.LaneDistance + other.FrontFromAxle); // 앞 범퍼에서 그 자리까지 남은 거리
                bool passes = false;
                for (int i = other.RouteIndex; i < route.Count && i <= other.RouteIndex + 3; i++)
                {
                    if (route[i] == crossLane)
                    {
                        toGo += crossStation;
                        passes = true;
                        break;
                    }
                    toGo += graph.lanes[route[i]].length;
                }
                if (passes)
                {
                    if (toGo > -pastNeeded && toGo < 5f) return false; // 그 자리 근처에 있다
                    bool committed = graph.lanes[other.CurrentLane].kind == RoadLaneKind.Connector; // 교차로 안에 이미 들어섰다
                    RoadLane otherLane = graph.lanes[other.CurrentLane];
                    bool atStopLine = graph.nodes[otherLane.to].kind == RoadNodeKind.StopLine
                        && otherLane.length - other.LaneDistance - other.FrontFromAxle < 1.5f; // 정지선 맨 앞에 섰거나 막 서려는 차: 곧 출발할 수 있다
                    if (toGo >= 5f && toGo < approach && (other.Speed > 0.5f || committed || atStopLine)) return false;
                }
            }

            // 위치로도 한 번 더 본다 (차선 밖에서 움직이는 차, 차선을 벗어나 돌아가는 차)
            Vector2 position = other.Position;
            if (Mathf.Abs(position.y - laneY) > 1.4f) continue;
            float along = other.Forward.x;
            if (westbound ? along > -0.3f : along < 0.3f) continue; // 그 차선 방향으로 가는 차만 본다

            float before = westbound ? position.x - x : x - position.x; // +면 아직 그 자리에 오지 않았다
            if (before > -(pastNeeded - 1f) && before < 5f) return false;        // 그 자리 근처에 있다
            if (before >= 5f && before < approach && other.Speed > 0.5f) return false; // 다가오는 중이다
        }
        return true;
    }

    /// <summary>
    /// 꺾이는 점들을 잇는 길의 모퉁이를 둥글게 다듬는다 (차가 돌 수 있도록). 반지름은 양옆 구간의 길이가 허락하는 만큼만 쓴다.
    /// </summary>
    public static List<Vector2> RoundCorners(List<Vector2> corners, float radius)
    {
        List<Vector2> path = new List<Vector2> { corners[0] };
        int last = corners.Count - 1;
        for (int i = 1; i < last; i++)
        {
            Vector2 into = corners[i] - corners[i - 1], outOf = corners[i + 1] - corners[i];
            float lengthIn = into.magnitude, lengthOut = outOf.magnitude;
            if (lengthIn < 0.001f || lengthOut < 0.001f) continue;
            into /= lengthIn;
            outOf /= lengthOut;

            float angle = Mathf.Atan2(into.x * outOf.y - into.y * outOf.x, Vector2.Dot(into, outOf)); // 도는 각도 (왼쪽이 +)
            float half = Mathf.Abs(angle) * 0.5f;
            if (half < 0.02f || half > 1.5f)
            {
                path.Add(corners[i]);
                continue;
            }

            // 모퉁이에서 물러나는 거리: 구간의 다른 쪽 끝도 모퉁이면 절반씩 나눠 쓴다
            float tangent = radius * Mathf.Tan(half);
            tangent = Mathf.Min(tangent, lengthIn * (i - 1 > 0 ? 0.5f : 1f) - 0.02f);
            tangent = Mathf.Min(tangent, lengthOut * (i + 1 < last ? 0.5f : 1f) - 0.02f);
            if (tangent < 0.05f)
            {
                path.Add(corners[i]);
                continue;
            }

            float r = tangent / Mathf.Tan(half);
            Vector2 start = corners[i] - into * tangent;
            Vector2 normal = angle > 0f ? new Vector2(-into.y, into.x) : new Vector2(into.y, -into.x);
            Vector2 center = start + normal * r;
            Vector2 spoke = start - center;
            int steps = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(angle) * r / 0.25f));
            for (int k = 0; k <= steps; k++)
            {
                float a = angle * k / steps;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                path.Add(center + new Vector2(spoke.x * cos - spoke.y * sin, spoke.x * sin + spoke.y * cos));
            }
        }
        path.Add(corners[last]);
        return path;
    }

    /// <summary>
    /// 이 진입 지점에서 출발해 펍 입구 앞을 지나가는 경로의 목적지를 고른다 (그래야 가는 길에 주차장으로 꺾을 수 있다). 없으면 false.
    /// </summary>
    public static bool ChoosePubRoute(RoadGraph graph, PubLotLayout layout, int entryNode, System.Random rng, out int exitNode)
    {
        exitNode = -1;
        List<int> exits = graph.NodesOfKind(RoadNodeKind.Exit);
        List<int> route = new List<int>();
        int first = rng.Next(Mathf.Max(1, exits.Count));
        for (int i = 0; i < exits.Count; i++)
        {
            int exit = exits[(first + i) % exits.Count];
            if (!RoadRoutePlanner.FindRoute(graph, entryNode, exit, route)) continue;

            for (int k = 0; k < route.Count; k++)
            {
                RoadLane lane = graph.lanes[route[k]];
                if (lane.kind != RoadLaneKind.Road) continue;
                Vector2 from = lane.points[0], to = lane.points[lane.points.Count - 1];

                // 서쪽으로 가는 차선이 입구 앞(꺾기 시작하는 자리)을 지나간다
                bool passesWestbound = to.x < from.x && Mathf.Abs(from.y - layout.westLaneY) < 0.3f
                    && from.x >= layout.enterX + TurnLead && to.x < layout.enterX;
                // 동쪽으로 가는 차선이 입구 앞을 지나간다 (꺾기 전에 속도를 줄일 거리가 있어야 한다)
                bool passesEastbound = to.x > from.x && Mathf.Abs(from.y - layout.eastLaneY) < 0.3f
                    && from.x < layout.enterX - TurnLead - 6f && to.x > layout.enterX - TurnLead;
                if (passesWestbound || passesEastbound)
                {
                    exitNode = exit;
                    return true;
                }
            }
        }
        return false;
    }
}
