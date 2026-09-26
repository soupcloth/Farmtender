using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class ParkingSlot 
{
    public Transform spot;
    public bool isOccupied;
    public bool isReserved; // 다른 차가 찜했는지 여부
}

public class PubParkingManager : MonoBehaviour
{
    public static PubParkingManager Instance { get; private set; }

    public Transform entranceNode; // 도로에서 공터로 진입하는 경유점
    public Transform exitNode;     // 공터에서 도로로 나가는 출구점
    public List<ParkingSlot> slots = new List<ParkingSlot>();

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

        // 슬롯 앞 통로(Aisle) + 최종 슬롯 추가 (공통, 직선 구간)
        if (targetSpot != null && entranceNode != null)
        {
            path.Enqueue(new Vector2(targetSpot.position.x, entranceNode.position.y));
            path.Enqueue(targetSpot.position);
        }

        return path;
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
