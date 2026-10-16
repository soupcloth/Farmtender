using UnityEngine;
using System.Collections.Generic;

/// <summary>슬롯이 어느 통로(레인)에서 진입하는지. South=건물 쪽(아래) 통로, North=위쪽 통로.</summary>
public enum ParkingLane { South, North }

[System.Serializable]
public class ParkingSlot
{
    public Transform spot;
    public ParkingLane lane;
    public bool isOccupied;
    public bool isReserved; // 다른 차가 찜했는지 여부
}

public class PubParkingManager : MonoBehaviour, IParkingLot
{
    public static PubParkingManager Instance { get; private set; }

    public Transform entranceNode; // 도로에서 공터로 진입하는 경유점
    public Transform exitNode;     // 공터에서 도로로 나가는 출구점
    public List<ParkingSlot> slots = new List<ParkingSlot>();

    [Header("Parking Lanes")]
    [Tooltip("건물 쪽(아래) 통로의 중심선. 이 Transform의 y 좌표만 사용한다.")]
    public Transform laneSouthNode;
    [Tooltip("위쪽 통로의 중심선. 이 Transform의 y 좌표만 사용한다.")]
    public Transform laneNorthNode;

    // 출구 정지선 Y
    public const float ExitStopLineY = 6.4f; // 펍 앞 도보(y 3 ~ 6)의 횡단보도 바로 위
    // 통로에서 주차칸 쪽으로 꺾기 시작하는 지점의 오프셋 / 코너 앞 직선 거리
    private const float TurnOffset = 0.9f;
    private const float StraightRun = 2.5f;
    /// <summary>
    /// 주차 차량이 아닌 차(예: 플레이어가 운전하다 내린 차)가 주차장 안 임의의 위치에 있을 때,
    /// 다른 주차칸을 밟지 않고 정지선(y=ExitStopLineY)까지 나가는 경로를 만든다.
    /// 주차장 구역 밖이면 false. stopX는 정지선의 x좌표(서쪽 출구 통로 또는 동쪽 입구 통로).
    /// </summary>
    public bool TryGetLotExitPath(Vector2 pos, out List<Vector2> path, out float stopX)
    {
        path = new List<Vector2>();
        stopX = 0f;
        if (exitNode == null || entranceNode == null || laneSouthNode == null || laneNorthNode == null) return false;

        float exitX = exitNode.position.x;
        float enterX = entranceNode.position.x;
        float laneS = laneSouthNode.position.y;
        float laneN = laneNorthNode.position.y;
        float blockLeft = exitX + 1.25f;   // 주차 블록 바깥 선 (통로와 블록의 경계)
        float blockRight = enterX - 1.25f;

        // 주차장 구역(통로 포함) 밖이면 일반 도로 복귀로 처리
        if (pos.x < exitX - 1.5f || pos.x > enterX + 1.5f || pos.y < ExitStopLineY - 0.5f || pos.y > laneN + 1.5f)
            return false;

        if (pos.x < blockLeft)
        {
            // 서쪽 출구 통로: 그대로 정지선까지 내려간다
            stopX = exitX;
            if (Mathf.Abs(pos.x - exitX) > 0.3f) path.Add(new Vector2(exitX, pos.y));
            path.Add(new Vector2(exitX, ExitStopLineY));
            return true;
        }

        if (pos.x > blockRight)
        {
            // 동쪽 입구 통로: 입차하는 차(x=웨이포인트 끝)와 겹치지 않게 약간 오른쪽 선으로 바로 내려간다
            stopX = enterX + 0.45f;
            path.Add(new Vector2(stopX, pos.y));
            path.Add(new Vector2(stopX, ExitStopLineY));
            return true;
        }

        if (pos.y < laneS - 2f) return false; // 건물 앞쪽 등 주차장 안이 아님

        // 주차 블록 사이/레인 위: 가까운 레인으로 나가서 서쪽 출구 통로로
        float laneY = Mathf.Abs(pos.y - laneS) <= Mathf.Abs(pos.y - laneN) ? laneS : laneN;
        stopX = exitX;
        if (Mathf.Abs(pos.y - laneY) > 0.3f) path.Add(new Vector2(pos.x, laneY));
        if (pos.x - exitX > StraightRun) path.Add(new Vector2(exitX + StraightRun, laneY));
        path.Add(new Vector2(exitX, laneY - TurnOffset));
        path.Add(new Vector2(exitX, ExitStopLineY));
        return true;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    // ── 차(RoadCar)가 주차칸을 맡아 두고, 채우고, 비우는 창구 (IParkingLot) ──

    bool IParkingLot.TryReserveOnLane(bool northLane, out int slot, out Vector2 position, out float yaw)
    {
        ParkingLane wanted = northLane ? ParkingLane.North : ParkingLane.South;
        for (int i = 0; i < slots.Count; i++)
        {
            ParkingSlot candidate = slots[i];
            if (candidate.isOccupied || candidate.isReserved || candidate.spot == null || candidate.lane != wanted) continue;

            candidate.isReserved = true;
            slot = i;
            position = candidate.spot.position;
            yaw = candidate.spot.eulerAngles.z; // 주차했을 때 차가 향하는 각도 (0 = 위쪽)
            return true;
        }

        slot = -1;
        position = Vector2.zero;
        yaw = 0f;
        return false;
    }

    void IParkingLot.Occupy(int slot) { OccupySlot(slot); }
    void IParkingLot.Release(int slot) { ReleaseSlot(slot); }

    /// <summary>
    /// 차가 드나들 때 쓰는 주차장 배치. 도로 차선의 위치는 도로 지도에 적어 둔 드나드는 자리(PubExit)에서 읽는다.
    /// 통로나 도로 차선을 찾지 못하면 false.
    /// </summary>
    public bool TryGetLayout(RoadGraph graph, out PubLotLayout layout)
    {
        layout = default(PubLotLayout);
        if (graph == null || entranceNode == null || exitNode == null || laneSouthNode == null || laneNorthNode == null) return false;

        layout.enterX = entranceNode.position.x;
        layout.exitX = exitNode.position.x;
        layout.laneSouthY = laneSouthNode.position.y;
        layout.laneNorthY = laneNorthNode.position.y;
        layout.exitStopY = ExitStopLineY;

        bool west = false, east = false;
        foreach (RoadAccess access in graph.accesses)
        {
            if (access.kind != RoadAccessKind.PubExit) continue;
            if (graph.DirectionAt(access.lane, access.distance).x < 0f)
            {
                layout.westLaneY = access.position.y;
                west = true;
            }
            else
            {
                layout.eastLaneY = access.position.y;
                east = true;
            }
        }
        return west && east;
    }

    public bool TryReserveSlot(out Transform targetSpot, out int slotIndex)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].isOccupied && !slots[i].isReserved)
            {
                slots[i].isReserved = true;
                targetSpot = slots[i].spot;
                slotIndex = i;
                return true;
            }
        }

        targetSpot = null;
        slotIndex = -1;
        return false;
    }

    public void OccupySlot(int index)
    {
        if (index >= 0 && index < slots.Count)
        {
            slots[index].isOccupied = true;
            slots[index].isReserved = false;
        }
    }

    public void ReleaseSlot(int index)
    {
        if (index >= 0 && index < slots.Count)
        {
            slots[index].isOccupied = false;
            slots[index].isReserved = false;
        }
    }

    private void OnDrawGizmos()
    {
        // 씬 뷰에서 슬롯의 위치를 노란색 기즈모 박스로 표시
        Gizmos.color = Color.yellow;
        foreach (var slot in slots)
        {
            if (slot.spot != null)
            {
                Gizmos.DrawWireCube(slot.spot.position, new Vector3(2f, 3f, 1f));
                
                // 방향 표시용 (앞면)
                Vector3 forwardPos = slot.spot.position + slot.spot.up * 1.5f;
                Gizmos.color = Color.red;
                Gizmos.DrawLine(slot.spot.position, forwardPos);
                Gizmos.color = Color.yellow;
            }
        }

        Gizmos.color = Color.green;
        if (entranceNode != null) Gizmos.DrawWireSphere(entranceNode.position, 0.5f);
        
        Gizmos.color = Color.blue;
        if (exitNode != null) Gizmos.DrawWireSphere(exitNode.position, 0.5f);
    }
}
