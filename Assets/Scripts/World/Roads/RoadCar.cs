using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도로 지도를 따라 목적지까지 스스로 달리는 차 (새 방식). 주행 계산은 RoadDriver가 하고, 여기서는 그 결과를 차에 적용한다.
/// 같은 방식의 다른 차들과는 간격을 지키고 교차로에서 순서를 지킨다 (RoadTraffic).
/// 사람이나 예전 방식 차 같은 다른 장애물은 아직 보지 않는다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class RoadCar : MonoBehaviour
{
    public RoadDriver.Settings settings = new RoadDriver.Settings();

    [Header("Blinkers")]
    [Tooltip("깜빡이가 켜졌다 꺼지는 간격(초)")]
    [SerializeField] private float blinkInterval = 0.35f;
    [SerializeField] private Color blinkerColor = new Color(1f, 0.75f, 0.1f, 1f);

    [Header("Debug Drawing")]
    [Tooltip("씬 화면에 남은 경로와 지금 따라가는 기준점을 그린다")]
    [SerializeField] private bool drawRoute = true;

    private GameObject blinkerLeft, blinkerRight;

    private readonly RoadDriver driver = new RoadDriver();
    private readonly List<int> route = new List<int>();
    private RoadGraph graph;
    private Rigidbody2D rb;
    private bool driving;

    public RoadDriver Driver => driver;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate; // 물리 간격 사이를 부드럽게 이어 그린다
    }

    /// <summary>
    /// entryNode에서 출발해 exitNode까지 가는 길을 찾아 달리기 시작한다. 길이 없으면 false (차는 움직이지 않는다).
    /// </summary>
    public bool Begin(RoadGraph roadGraph, int entryNode, int exitNode)
    {
        if (roadGraph == null || !RoadRoutePlanner.FindRoute(roadGraph, entryNode, exitNode, route)) return false;

        graph = roadGraph;
        driver.Begin(graph, route, settings);

        // 출발 자리에 바로 놓는다 (보간 때문에 이전 자리에서 끌려오지 않게 Transform과 Rigidbody를 함께 맞춘다)
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        transform.SetPositionAndRotation(driver.Position, Quaternion.Euler(0f, 0f, driver.Yaw));
        rb.position = driver.Position;
        rb.rotation = driver.Yaw;

        driving = true;
        return true;
    }

    private void OnDestroy()
    {
        driver.Dispose(); // 교통 관리에서 빠진다 (목적지에 도착하지 않고 사라지는 경우에도)
    }

    private void Update()
    {
        if (!driving) return;

        // 깜빡이: 돌 방향 쪽 앞 모서리의 불이 깜빡인다
        RoadTurn turn = driver.UpcomingTurn;
        bool lit = turn != RoadTurn.Straight && Mathf.Repeat(Time.time, blinkInterval * 2f) < blinkInterval;
        if (turn != RoadTurn.Straight && blinkerLeft == null) CreateBlinkers();
        if (blinkerLeft != null) blinkerLeft.SetActive(lit && turn == RoadTurn.Left);
        if (blinkerRight != null) blinkerRight.SetActive(lit && turn == RoadTurn.Right);
    }

    // 깜빡이 불 두 개(왼쪽, 오른쪽 앞 모서리)를 만든다. 차 그림과 같은 네모를 작게 줄여 쓴다
    private void CreateBlinkers()
    {
        SpriteRenderer body = GetComponent<SpriteRenderer>();
        blinkerLeft = CreateBlinker("Blinker_Left", -0.36f, body);
        blinkerRight = CreateBlinker("Blinker_Right", 0.36f, body);
    }

    private GameObject CreateBlinker(string blinkerName, float localX, SpriteRenderer body)
    {
        GameObject obj = new GameObject(blinkerName);
        obj.transform.SetParent(transform, false);
        obj.transform.localPosition = new Vector3(localX, 0.42f, 0f); // 차 크기를 1로 본 좌표 (앞쪽 모서리)
        obj.transform.localScale = new Vector3(0.24f, 0.14f, 1f);
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        if (body != null)
        {
            sr.sprite = body.sprite;
            sr.sortingLayerID = body.sortingLayerID;
            sr.sortingOrder = body.sortingOrder + 1;
        }
        sr.color = blinkerColor;
        obj.SetActive(false);
        return obj;
    }

    private void FixedUpdate()
    {
        if (!driving) return;

        driver.Step(Time.fixedDeltaTime);
        rb.MovePosition(driver.Position);
        rb.MoveRotation(driver.Yaw);

        if (driver.Finished)
        {
            driving = false;
            Destroy(gameObject); // 목적지(맵 밖으로 나가는 곳)에 도착
        }
    }

    private void OnDrawGizmos()
    {
        if (!drawRoute || !driving || graph == null) return;

        // 남은 경로: 초록 선
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.9f);
        IReadOnlyList<int> lanes = driver.Route;
        for (int i = driver.RouteIndex; i < lanes.Count; i++)
        {
            List<Vector2> pts = graph.lanes[lanes[i]].points;
            for (int k = 1; k < pts.Count; k++) Gizmos.DrawLine(pts[k - 1], pts[k]);
        }

        // 지금 따라가는 기준점(빨강)과 뒷바퀴 축(파랑). 두 점이 겹쳐 있으면 차선 위를 정확히 달리는 중이다
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(driver.ReferencePoint, 0.15f);
        Gizmos.color = new Color(0.3f, 0.6f, 1f, 1f);
        Gizmos.DrawSphere(driver.RearAxle, 0.12f);

        // 정지선에서 기다리는 중: 차 위에 노란 고리
        if (driver.WaitingAtStopLine)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(driver.Position, 1.6f);
        }
    }
}
