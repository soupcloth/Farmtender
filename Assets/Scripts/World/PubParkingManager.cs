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

    // 출구 정지선 Y (CarAI의 출차 정지선 판정과 같은 값)
    public const float ExitStopLineY = 4.5f;
    // 통로에서 주차칸 쪽으로 꺾기 시작하는 지점의 오프셋 / 코너 앞 직선 거리
    private const float TurnOffset = 0.9f;
    private const float StraightRun = 2.5f;
    // 입구에서 레인으로 꺾을 때: 레인 높이 이만큼 아래까지 직진한 뒤, 서쪽으로 이만큼 가며 레인에 합류
    private const float LaneCornerRise = 0.9f;
    private const float LaneCornerRun = 1.2f;

    [Header("Enter Waypoints")]
    [Tooltip("서행 차선(서쪽 이동)에서 좌회전으로 진입하는 차량용 웨이포인트. 진입 순서대로 배치.")]
    [SerializeField] private Transform[] enterWaypointsLeftTurn;

    [Tooltip("동행 차선(동쪽 이동)에서 우회전으로 진입하는 차량용 웨이포인트. 진입 순서대로 배치.")]
    [SerializeField] private Transform[] enterWaypointsRightTurn;

    [Tooltip("북쪽에서 남쪽으로 진입하는 차량용 웨이포인트. 진입 순서대로 배치.")]
    [SerializeField] private Transform[] enterWaypointsFromNorth;

    /// <summary>
    /// 차량의 현재 위치(carPosition) 및 주행 방향(carDirection)을 기반으로 진입 방향을 판별하여
    /// 해당 입차 웨이포인트 경로를 Queue로 반환한다.
    /// 마지막에 슬롯 앞 통로(Aisle)와 최종 슬롯 위치를 자동 추가.
    /// </summary>
    public Queue<Vector2> GetEnterPath(Vector2 carPosition, Vector2 carDirection, Transform targetSpot)
    {
        Debug.Log($"[ParkingManager] 차 진입 요청 - 위치: {carPosition}, 전달된 방향벡터: {carDirection}");

        var path = new Queue<Vector2>();

        // 주행 방향으로 진입 차선 판별
        Transform[] waypoints;
        if (carDirection.y < -0.5f)
        {
            // 북쪽에서 남쪽으로 가는 차 -> 직진/기타 진입
            Debug.Log("=> 북쪽 진입(North) 궤적 할당됨");
            waypoints = enterWaypointsFromNorth;
        }
        else if (carDirection.x > 0.5f)
        {
            // 동쪽으로 가는 차 -> 우회전 진입
            Debug.Log("=> 우회전(Right) 궤적 할당됨 (동쪽 이동)");
            waypoints = enterWaypointsRightTurn;
        }
        else
        {
            // 서쪽으로 가는 차 -> 좌회전 진입
            Debug.Log("=> 좌회전(Left) 궤적 할당됨 (서쪽 이동)");
            waypoints = enterWaypointsLeftTurn;
        }

        if (waypoints != null && waypoints.Length > 0)
        {
            List<Vector2> pts = new List<Vector2>();
            
            foreach (var wp in waypoints)
            {
                if (wp != null) pts.Add(wp.position);
            }

            if (pts.Count >= 2)
            {
                // 가상의 시작점(p0)과 끝점(p3) 생성 (방향 유추)
                Vector2 pFirstVirtual = pts[0] + (pts[0] - pts[1]);
                Vector2 pLastVirtual = pts[pts.Count - 1] + (pts[pts.Count - 1] - pts[pts.Count - 2]);

                List<Vector2> splinePts = new List<Vector2>();
                splinePts.Add(pFirstVirtual);
                splinePts.AddRange(pts);
                splinePts.Add(pLastVirtual);

                int segments = splinePts.Count - 3;
                for (int i = 0; i < segments; i++)
                {
                    Vector2 p0 = splinePts[i];
                    Vector2 p1 = splinePts[i + 1];
                    Vector2 p2 = splinePts[i + 2];
                    Vector2 p3 = splinePts[i + 3];

                    if (i == 0)
                    {
                        path.Enqueue(p1); // 첫 시작점 명시적 추가
                    }

                    int resolution = 10;
                    for (int j = 1; j <= resolution; j++)
                    {
                        float t = j / (float)resolution;
                        path.Enqueue(GetCatmullRomPosition(t, p0, p1, p2, p3));
                    }
                }
            }
            else if (pts.Count == 1)
            {
                path.Enqueue(pts[0]);
            }
        }

        // 주차장 내부 구간: 다른 주차칸을 밟지 않도록 통로(레인)만 따라가서 목표 칸으로 들어간다.
        if (targetSpot != null)
        {
            // 웨이포인트 경로가 끝난 지점(Aisle)에서 그대로 이어서 레인으로 꺾는다.
            // (입구 통로 x로 옆걸음 하면 오른쪽으로 한 번 꺾였다가 돌아오는 현상이 생긴다)
            float startX = entranceNode != null ? entranceNode.position.x : 0f;
            foreach (Vector2 q in path) startX = q.x; // 큐의 마지막 원소 = 경로 끝점

            foreach (Vector2 p in BuildLotEnterPoints(targetSpot, startX))
                path.Enqueue(p);
        }

        return path;
    }

    private int FindSlotIndex(Transform spot)
    {
        for (int i = 0; i < slots.Count; i++)
            if (slots[i].spot == spot) return i;
        return -1;
    }

    private bool TryGetLaneY(ParkingSlot slot, out float laneY)
    {
        Transform lane = slot.lane == ParkingLane.South ? laneSouthNode : laneNorthNode;
        laneY = lane != null ? lane.position.y : 0f;
        return lane != null;
    }

    /// <summary>
    /// 입차 웨이포인트 끝점(startX)에서 계속 위로 올라가다 슬롯의 레인으로 좌회전하고,
    /// 레인을 따라 이동한 뒤 주차칸으로 꺾어 들어가는 점들.
    /// 레인 밖(=다른 주차칸 위)으로는 나가지 않는다.
    /// </summary>
    private List<Vector2> BuildLotEnterPoints(Transform targetSpot, float startX)
    {
        var pts = new List<Vector2>();
        int idx = FindSlotIndex(targetSpot);
        Vector2 spotPos = targetSpot.position;
        float laneY = 0f;

        if (idx < 0 || entranceNode == null || !TryGetLaneY(slots[idx], out laneY))
        {
            // 레인 정보가 없으면 예전 방식(통로 y → 슬롯)으로 폴백
            if (entranceNode != null) pts.Add(new Vector2(spotPos.x, entranceNode.position.y));
            pts.Add(spotPos);
            return pts;
        }

        float toward = Mathf.Sign(spotPos.y - laneY); // 레인에서 주차칸이 있는 쪽
        float cornerX = startX - LaneCornerRun;

        pts.Add(new Vector2(startX, laneY - LaneCornerRise));         // 같은 x로 계속 직진
        pts.Add(new Vector2(cornerX, laneY));                         // 레인으로 완만하게 좌회전
        if (spotPos.x < cornerX - StraightRun)
            pts.Add(new Vector2(spotPos.x + StraightRun, laneY));     // 코너 앞 직선
        pts.Add(new Vector2(spotPos.x, laneY + toward * TurnOffset)); // 주차칸 쪽으로 꺾는 지점
        pts.Add(spotPos);
        return pts;
    }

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

    /// <summary>
    /// 주차칸 → 레인 → 출구 통로(exitNode.x) → 출구 정지선까지의 출차 경로.
    /// 마지막 점은 항상 (exitNode.x, ExitStopLineY) 이다.
    /// </summary>
    public List<Vector2> GetExitPath(int slotIndex)
    {
        var pts = new List<Vector2>();
        float exitX = exitNode != null ? exitNode.position.x : -21f;
        float laneY = 0f;

        if (slotIndex >= 0 && slotIndex < slots.Count && slots[slotIndex].spot != null
            && TryGetLaneY(slots[slotIndex], out laneY))
        {
            Vector2 spotPos = slots[slotIndex].spot.position;
            float toward = Mathf.Sign(spotPos.y - laneY);

            pts.Add(new Vector2(spotPos.x, laneY + toward * TurnOffset)); // 칸에서 레인으로 나오는 지점
            if (spotPos.x - exitX > StraightRun)
                pts.Add(new Vector2(exitX + StraightRun, laneY));         // 레인을 따라 서쪽으로
            pts.Add(new Vector2(exitX, laneY - toward * TurnOffset));     // 출구 통로로 꺾기
        }
        else if (exitNode != null)
        {
            pts.Add(exitNode.position); // 레인 정보가 없으면 예전 방식
        }

        pts.Add(new Vector2(exitX, ExitStopLineY));
        return pts;
    }

    private Vector2 GetCatmullRomPosition(float t, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3)
    {
        Vector2 a = 2f * p1;
        Vector2 b = p2 - p0;
        Vector2 c = 2f * p0 - 5f * p1 + 4f * p2 - p3;
        Vector2 d = -p0 + 3f * p1 - 3f * p2 + p3;

        return 0.5f * (a + (b * t) + (c * t * t) + (d * t * t * t));
    }

    /// <summary>
    /// 외부에서 좌/우/북측 진입 웨이포인트 배열을 주입(Inject)합니다.
    /// </summary>
    public void SetEnterWaypoints(Transform[] leftTurnWaypoints, Transform[] rightTurnWaypoints, Transform[] northWaypoints)
    {
        this.enterWaypointsLeftTurn = leftTurnWaypoints;
        this.enterWaypointsRightTurn = rightTurnWaypoints;
        this.enterWaypointsFromNorth = northWaypoints;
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

    // ── 새 방식 차(RoadCar)용 창구 (IParkingLot). 예전 방식 차와 같은 칸 목록을 함께 쓴다 ──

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
    /// 새 방식 차가 드나들 때 쓰는 주차장 배치. 도로 차선의 위치는 도로 지도에 적어 둔 드나드는 자리(PubExit)에서 읽는다.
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
