using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 도로 지도를 따라 목적지까지 스스로 달리는 차. 주행 계산은 RoadDriver가 하고, 여기서는 그 결과를 차에 적용한다.
/// 같은 방식의 다른 차들과는 간격을 지키고 교차로에서 순서를 지킨다 (RoadTraffic).
/// 사람, 건물, 서 있는 차 같은 장애물은 물리 검사로 보고(IRoadSensor), 앞에서 서고 경적을 울린 뒤 옆으로 돌아간다.
/// 도로 밖으로 돌아갈 때는 밑에 깔린 작물을 밟아 없앤다.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class RoadCar : MonoBehaviour, IRoadSensor, IDrivableCar
{
    public RoadDriver.Settings settings = new RoadDriver.Settings();

    [Header("Blinkers")]
    [Tooltip("깜빡이가 켜졌다 꺼지는 간격(초)")]
    [SerializeField] private float blinkInterval = 0.35f;
    [SerializeField] private Color blinkerColor = new Color(1f, 0.75f, 0.1f, 1f);
    [Tooltip("깜빡이와 경적 표시에 쓰는 네모 그림 (비워 두면 차 그림을 줄여 쓴다)")]
    [SerializeField] private Sprite lampSprite;
    [Tooltip("방향별 그림을 쓰는 차: 깜빡이의 앞쪽 위치 (0.5가 앞 범퍼 끝, 0이 차 가운데). 테두리 선 안쪽에 오게 조금 들인다")]
    [SerializeField] private float blinkerForward = 0.47f;
    [Tooltip("방향별 그림을 쓰는 차: 깜빡이 높이 (차 바닥 0 ~ 지붕 1)")]
    [SerializeField] private float blinkerHeight = 0.45f;
    [Tooltip("방향별 그림을 쓰는 차: 깜빡이를 옆면에서 안쪽으로 들이는 정도 (0.5가 옆면, 0이 가운데)")]
    [SerializeField] private float blinkerSide = 0.4f;
    [Tooltip("방향별 그림을 쓰는 차: 깜빡이 크기 (픽셀)")]
    [SerializeField] private int blinkerPixels = 2;
    [Tooltip("깜빡이·경적 표시 재질. 조명을 받지 않는(Unlit) 재질이면 밤에도 어두워지지 않는다")]
    [SerializeField] private Material lampMaterial;
    [Tooltip("깜빡이가 켜질 때 함께 켜는 빛 (Light2D가 붙은 꺼 둔 오브젝트). 주변 차체와 땅을 물들여 잘 보이게 한다")]
    [SerializeField] private GameObject blinkerGlow;

    [Header("Headlights")]
    [Tooltip("바깥 밝기(DayNightCycle)가 이 값보다 어두우면 전조등을 켠다")]
    [SerializeField] private float headlightsBelow = 0.7f;
    [SerializeField] private Color headlightColor = new Color(1f, 0.88f, 0.45f, 1f);
    [Tooltip("전조등 불빛 (차와 사람 위에 더하기로 덧칠하는 빛 그림, 꺼 둔 오브젝트). 범퍼 조금 앞 바닥에서 시작해 차 앞으로 넓어진다")]
    [SerializeField] private GameObject headlightBeam;
    [Tooltip("네모 차(방향별 그림이 없는 차)에서 빛이 시작하는 자리가 앞 범퍼에서 얼마나 앞인지 (칸)")]
    [SerializeField] private float headlightPoolAhead = 0f;


    [Header("Debug Drawing")]
    [Tooltip("씬 화면에 남은 경로와 지금 따라가는 기준점을 그린다")]
    [SerializeField] private bool drawRoute = true;

    [Header("Honk")]
    [Tooltip("경적 소리가 닿는 거리 (이 안의 동물, 사람이 반응한다)")]
    [SerializeField] private float honkRadius = 3.5f;
    [Tooltip("경적을 울릴 때 차 앞에 표시가 떠 있는 시간(초)")]
    [SerializeField] private float honkMarkSeconds = 0.5f;

    [Header("After Player Exit")]
    [Tooltip("플레이어가 내린 자리가 차선에서 이 거리 안이면 차선으로 돌아가 다시 달린다. 더 멀면 그 자리에 버려진다")]
    [SerializeField] private float rejoinDistance = 3.5f;
    [Tooltip("버려진 차가 화면 밖에 이 시간(초) 넘게 있으면 사라진다")]
    [SerializeField] private float abandonedDespawnSeconds = 20f;
    [Tooltip("길이 없어 서 있는 차가 다시 길을 찾아보는 간격(초)")]
    [SerializeField] private float returnRetrySeconds = 6f;

    [Header("Off Road")]
    [Tooltip("도로 밖을 달릴 때 밑에 깔린 작물을 밟아 없앤다")]
    [SerializeField] private bool trampleCrops = true;

    private GameObject blinkerLeft, blinkerRight, honkMark;
    private readonly List<GameObject> headlights = new List<GameObject>(); // 전조등 조각들 (그림 위 불빛, 땅을 비추는 빛)
    private bool headlightsOn;

    // 전조등을 켠 차들 (빛을 받는 대상이 자기가 빛 안에 있는지 볼 때 쓴다)
    private static readonly List<RoadCar> litCars = new List<RoadCar>();

    private float honkMarkUntil;
    private BoxCollider2D bodyCollider;
    private SpriteRenderer bodyRenderer; // 차 그림 (자식 오브젝트에 있을 수 있다)
    private RoadCarSprite carSprite;     // 방향별 그림을 쓰는 차만 있다 (깜빡이를 그림 속 모서리에 붙인다)
    private static readonly Collider2D[] sensorHits = new Collider2D[24];
    private static readonly Collider2D[] sensorTightHits = new Collider2D[24];

    private readonly RoadDriver driver = new RoadDriver();
    private readonly List<int> route = new List<int>();
    private RoadGraph graph;
    private Rigidbody2D rb;
    private bool driving;
    private PubVisit pubVisit; // 펍에 들르는 차만 가진다
    private bool playerDriven;
    private float abandonedOffscreenTime;
    private string loggedDetourFailure; // 콘솔에 이미 남긴 "돌아갈 길 없음" 까닭 (같은 것을 되풀이해 남기지 않는다)
    private int goalNode = -1;      // 원래 가려던 목적지 (플레이어가 몰고 다닌 뒤에도 기억한다)
    private RoadReturn roadReturn;  // 도로에서 멀리 떨어진 곳에서 도로로 돌아가는 중일 때만 있다
    private float nextReturnTry;
    private static readonly System.Random pubRandom = new System.Random();
    private Color normalColor = Color.white;
    private bool passengerSent; // 이번 주차에서 손님을 펍에 내려 보냈는지

    public RoadDriver Driver => driver;

    /// <summary>
    /// 차 크기(칸)를 바꾼다: 충돌 상자, 앞 범퍼·뒷바퀴 위치, 바퀴 간격. 출발(Begin) 전에 부른다.
    /// 범퍼와 바퀴는 길이 2.5칸 차의 비율(뒷바퀴 축은 중심에서 길이의 0.32 뒤, 바퀴 간격은 길이의 0.64)을 그대로 따른다.
    /// </summary>
    public void SetBodySize(float length, float width)
    {
        if (length <= 0f || width <= 0f) return;

        if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();
        if (bodyCollider != null)
        {
            Vector3 scale = bodyCollider.transform.lossyScale;
            float sx = Mathf.Abs(scale.x) > 0.0001f ? Mathf.Abs(scale.x) : 1f;
            float sy = Mathf.Abs(scale.y) > 0.0001f ? Mathf.Abs(scale.y) : 1f;
            bodyCollider.size = new Vector2(width / sx, length / sy);
        }

        settings.frontBumperOffset = length * 0.5f;
        settings.rearAxleOffset = length * 0.32f;
        settings.wheelbase = length * 0.64f;
        settings.bodyWidth = width;
    }

    private void Awake()
    {
        bodyRenderer = GetComponentInChildren<SpriteRenderer>(true);
        // 빛을 받는 대상이 같은 빛 그림 재질·색으로 몸을 밝히도록 알려 준다
        SpriteRenderer beamLook = headlightBeam != null ? headlightBeam.GetComponent<SpriteRenderer>() : null;
        if (beamLook != null) HeadlightReceiver.SetColor(beamLook.color);
        carSprite = GetComponentInChildren<RoadCarSprite>(true);
        if (bodyRenderer != null) normalColor = bodyRenderer.color; // 원래 색 (손님 차는 만들어진 뒤에 다른 색으로 칠해진다)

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
        goalNode = exitNode;
        driver.Begin(graph, route, settings);
        driver.Sensor = this;
        driver.OnHonk = HandleHonk;

        // 출발 자리에 바로 놓는다 (보간 때문에 이전 자리에서 끌려오지 않게 Transform과 Rigidbody를 함께 맞춘다)
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        transform.SetPositionAndRotation(driver.Position, Quaternion.Euler(0f, 0f, driver.Yaw));
        rb.position = driver.Position;
        rb.rotation = driver.Yaw;

        driving = true;
        return true;
    }

    /// <summary>
    /// 가는 길에 펍에 들르게 한다 (Begin 다음에 부른다). 주차장 입구 앞을 지나는 경로여야 들어갈 수 있다.
    /// </summary>
    public void VisitPub(PubLotLayout layout, IParkingLot lot, System.Random rng)
    {
        if (!driving || lot == null) return;
        settings.allowReroute = false; // 목적지가 정해져 있으므로, 막혀도 다른 출구로 바꾸지 않는다
        pubVisit = new PubVisit(driver, graph, layout, lot, rng);
    }

    private void OnDestroy()
    {
        litCars.Remove(this);
        if (pubVisit != null) pubVisit.Cancel(); // 맡아 둔 주차칸을 돌려준다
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

        // 전조등: 날이 어두워지면 켜고 밝아지면 끈다. 주차해 있거나 버려져 서 있는 동안에는 끄고, 다시 출발하거나 플레이어가 타면 켠다
        // (출구 정지선에서 합류를 기다리는 차도 Parked로 표시되지만, 그때는 켜 둔다)
        bool parkedInSlot = pubVisit != null && pubVisit.State == PubVisit.Phase.Parked;
        bool idle = parkedInSlot || (driver.Abandoned && !playerDriven);
        bool lightsOn = DayNightCycle.OutdoorIntensity < headlightsBelow && !idle;
        if (lightsOn && headlights.Count == 0) CreateHeadlights();
        if (lightsOn != headlightsOn)
        {
            headlightsOn = lightsOn;
            foreach (GameObject part in headlights) if (part != null) part.SetActive(lightsOn);
            if (lightsOn) litCars.Add(this);
            else litCars.Remove(this);
        }


        // 경적 표시: 울린 직후 잠깐 차 앞에 흰 막대가 뜬다
        bool honking = Time.time < honkMarkUntil;
        if (honking && honkMark == null)
        {
            honkMark = CreateLamp("Honk_Mark", Color.white);
            if (carSprite != null)
            {
                // 그림 위: 앞 범퍼 위쪽에 짧은 흰 막대 (차가 어느 쪽을 보든 보이게)
                honkMark.transform.localScale = new Vector3(6f, 1f, 1f) / 16f;
                carSprite.AttachLamp(honkMark.GetComponent<SpriteRenderer>(), RoadCarSprite.Anchor.FrontBumper, 0.62f, 0f, 1f, true,
                    new Vector2(0f, 10f)); // 앞 범퍼보다 조금 위에 띄운다
            }
            else
            {
                PlaceOnBody(honkMark.transform, 0f, 0.62f, 0.7f, 0.1f);
            }
        }
        if (honkMark != null) honkMark.SetActive(honking);
    }

    // 깜빡이 불 두 개(왼쪽, 오른쪽 앞 모서리)를 만든다.
    // 방향별 그림을 쓰는 차는 그림 속 앞 모서리에 붙이고(가려지는 쪽은 숨긴다), 아니면 차와 함께 도는 네모 위에 놓는다
    private void CreateBlinkers()
    {
        blinkerLeft = CreateLamp("Blinker_Left", blinkerColor);
        blinkerRight = CreateLamp("Blinker_Right", blinkerColor);
        if (carSprite != null)
        {
            Vector3 size = new Vector3(blinkerPixels, blinkerPixels, 1f) / 16f;
            blinkerLeft.transform.localScale = size;
            blinkerRight.transform.localScale = size;
            AddGlow(blinkerLeft);
            AddGlow(blinkerRight);
            // 그림에 깜빡이 자리 기록(car_positions.json)이 있으면 그 자리, 없으면 아래 비율로 계산한 자리
            carSprite.AttachLamp(blinkerLeft.GetComponent<SpriteRenderer>(), RoadCarSprite.Anchor.LeftIndicator,
                blinkerForward, blinkerSide, blinkerHeight, false, Vector2.zero);
            carSprite.AttachLamp(blinkerRight.GetComponent<SpriteRenderer>(), RoadCarSprite.Anchor.RightIndicator,
                blinkerForward, -blinkerSide, blinkerHeight, false, Vector2.zero);
        }
        else
        {
            PlaceOnBody(blinkerLeft.transform, -0.36f, 0.42f, 0.24f, 0.14f); // 차 크기를 1로 본 좌표 (앞쪽 모서리)
            PlaceOnBody(blinkerRight.transform, 0.36f, 0.42f, 0.24f, 0.14f);
        }
    }

    // 깜빡이와 경적 표시에 쓰는 작은 네모. 차 그림보다 한 칸 앞에 그린다
    private GameObject CreateLamp(string lampName, Color color)
    {
        GameObject obj = new GameObject(lampName);
        obj.transform.SetParent(transform, false);
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        if (lampSprite != null) sr.sprite = lampSprite;
        if (lampMaterial != null) sr.sharedMaterial = lampMaterial;
        if (bodyRenderer != null)
        {
            if (sr.sprite == null) sr.sprite = bodyRenderer.sprite;
            sr.sortingLayerID = bodyRenderer.sortingLayerID;
            sr.sortingOrder = bodyRenderer.sortingOrder + 1;
            sr.spriteSortPoint = bodyRenderer.spriteSortPoint;
        }
        sr.color = color;
        obj.SetActive(false);
        return obj;
    }

    // 전조등: 그림 속 앞 모서리의 밝은 점 두 개(가려지는 쪽은 숨김)와, 앞 범퍼에서 앞으로 넓어지는 픽셀풍 빛 하나
    private void CreateHeadlights()
    {
        Vector2 body = BodySize();
        Vector3 scale = transform.lossyScale;
        float sx = Mathf.Abs(scale.x) > 0.0001f ? Mathf.Abs(scale.x) : 1f;
        float sy = Mathf.Abs(scale.y) > 0.0001f ? Mathf.Abs(scale.y) : 1f;

        foreach (float side in new[] { 1f, -1f }) // 1 = 왼쪽, -1 = 오른쪽
        {
            if (carSprite != null)
            {
                GameObject lamp = CreateLamp(side > 0f ? "Headlight_Left" : "Headlight_Right", headlightColor);
                lamp.transform.localScale = new Vector3(blinkerPixels, blinkerPixels, 1f) / 16f;
                carSprite.AttachLamp(lamp.GetComponent<SpriteRenderer>(),
                    side > 0f ? RoadCarSprite.Anchor.LeftHeadlight : RoadCarSprite.Anchor.RightHeadlight,
                    blinkerForward, side * blinkerSide * 0.8f, blinkerHeight, false, Vector2.zero);
                headlights.Add(lamp);
            }

        }

        if (headlightBeam != null)
        {
            // 바닥에 까는 빛 그림: 범퍼 앞 바닥에서 차 앞으로 넓어진다. 차와 사람보다 아래에 그려지고,
            // 빛 안의 사람·차는 HeadlightReceiver가 빛이 닿는 픽셀만 밝힌다
            GameObject beam = Instantiate(headlightBeam, transform, false);
            beam.name = "Headlight_Beam";
            // 차 그림이 SortingGroup으로 묶여도 빛은 그 안에 들지 않고 바닥 높이(정렬 2)에 따로 그려지게 한다
            SpriteRenderer beamSr = beam.GetComponent<SpriteRenderer>();
            SortingGroup beamGroup = beam.AddComponent<SortingGroup>();
            beamGroup.sortAtRoot = true;
            if (beamSr != null) { beamGroup.sortingLayerID = beamSr.sortingLayerID; beamGroup.sortingOrder = beamSr.sortingOrder; }
            if (carSprite != null)
            {
                // 방향별 그림을 쓰는 차: 앞 범퍼 앞 바닥에 붙이고, 그림처럼 위아래로 눌린 바닥 위로 뻗게 한다
                carSprite.AttachGroundLight(beam.transform);
            }
            else
            {
                // 네모 차: 차와 함께 도는 앞 범퍼 가운데
                beam.transform.localPosition = new Vector3(0f, (body.y * 0.5f + headlightPoolAhead) / sy, 0f);
                beam.transform.localRotation = Quaternion.identity;
            }
            headlights.Add(beam);
        }
    }

    // 깜빡이에 빛을 붙인다 (깜빡이와 함께 켜지고 꺼진다). 깜빡이의 작은 배율을 받지 않게 되돌려 둔다
    private void AddGlow(GameObject lamp)
    {
        if (blinkerGlow == null) return;
        GameObject glow = Instantiate(blinkerGlow, lamp.transform, false);
        glow.name = "Glow";
        glow.transform.localPosition = Vector3.zero;
        Vector3 scale = lamp.transform.localScale;
        glow.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, scale.x), 1f / Mathf.Max(0.0001f, scale.y), 1f);
        LightAllLayers(glow);
        glow.SetActive(true);
    }

    // 복사한 빛이 비출 정렬 레이어가 비어 있으면 모든 레이어를 비추게 한다.
    // (꺼 둔 차 원본 안에서 만든 Light2D는 이 목록이 빈 채로 저장되어, 그대로 복사하면 아무것도 비추지 않는다)
    private static void LightAllLayers(GameObject obj)
    {
        UnityEngine.Rendering.Universal.Light2D light = obj.GetComponent<UnityEngine.Rendering.Universal.Light2D>();
        if (light == null || (light.targetSortingLayers != null && light.targetSortingLayers.Length > 0)) return;
        SortingLayer[] all = SortingLayer.layers;
        int[] ids = new int[all.Length];
        for (int i = 0; i < all.Length; i++) ids[i] = all[i].id;
        light.targetSortingLayers = ids;
    }

    // 차 크기(충돌 상자)를 1로 본 위치와 크기로 놓는다. 차 오브젝트의 배율이 1이든 차 크기만큼이든 같은 자리에 온다
    private void PlaceOnBody(Transform t, float x, float y, float width, float height)
    {
        Vector2 body = BodySize();
        Vector3 scale = transform.lossyScale;
        float sx = Mathf.Abs(scale.x) > 0.0001f ? Mathf.Abs(scale.x) : 1f;
        float sy = Mathf.Abs(scale.y) > 0.0001f ? Mathf.Abs(scale.y) : 1f;
        t.localPosition = new Vector3(x * body.x / sx, y * body.y / sy, 0f);
        t.localScale = new Vector3(width * body.x / sx, height * body.y / sy, 1f);
    }

    private void FixedUpdate()
    {
        if (!driving || playerDriven) return; // 플레이어가 모는 동안은 PlayerCarDriver가 움직인다

        if (driver.Abandoned)
        {
            // 길이 없어서 서 있는 차: 가끔 다시 길을 찾아본다 (막고 있던 것이 치워졌을 수 있다)
            if (Time.time >= nextReturnTry)
            {
                nextReturnTry = Time.time + returnRetrySeconds;
                driver.SetPose(rb.position, rb.rotation, 0f);
                if (TryReturnToRoad()) return;
                driver.Abandon(); // 길 찾기를 시도하며 풀린 상태를 다시 세워 둔다
            }
            UpdateAbandoned();
            return;
        }

        if (roadReturn != null)
        {
            roadReturn.Step(Time.fixedDeltaTime);
            if (roadReturn.State == RoadReturn.Phase.Done) roadReturn = null;
            else if (roadReturn.State == RoadReturn.Phase.Failed)
            {
                roadReturn = null;
                driver.Abandon();
                nextReturnTry = Time.time + returnRetrySeconds;
                return;
            }
        }

        if (pubVisit != null)
        {
            pubVisit.Step(Time.fixedDeltaTime);

            // 주차를 마치면 손님이 내려 펍으로 걸어간다. 손님이 돌아올 때까지 출차하지 않는다
            if (pubVisit.State == PubVisit.Phase.Parked && !passengerSent && PubCustomerManager.Instance != null)
            {
                passengerSent = true;
                pubVisit.PassengerAway = PubCustomerManager.Instance.SpawnFor(this, rb.position) != null;
            }
            if (pubVisit.State == PubVisit.Phase.Done)
            {
                // 들르지 못하고 지나가는 경우: 까닭을 콘솔에 남기고, 손님 차 색을 보통 차 색으로 되돌린다
                if (pubVisit.SkippedReason != null)
                {
                    Debug.Log("[RoadCar] " + name + ": 펍에 들르지 않고 지나갑니다 (" + pubVisit.SkippedReason + ")");
                    if (bodyRenderer != null) bodyRenderer.color = normalColor;
                }
                pubVisit = null; // 펍 방문이 끝났다: 이제 보통 차처럼 달린다
                settings.allowReroute = true;
            }
        }

        driver.Step(Time.fixedDeltaTime);
        if (driver.LastDetourFailure != null && driver.LastDetourFailure != loggedDetourFailure)
            Debug.Log("[RoadCar] " + name + ": 막혀서 돌아가려 했지만 길이 없습니다 — " + driver.LastDetourFailure);
        loggedDetourFailure = driver.LastDetourFailure;
        rb.MovePosition(driver.Position);
        rb.MoveRotation(driver.Yaw);

        if (trampleCrops && (driver.Detouring || driver.Maneuvering) && !graph.IsOnRoad(driver.Position)) TrampleCropsUnder();

        if (driver.Finished)
        {
            driving = false;
            Destroy(gameObject); // 목적지(맵 밖으로 나가는 곳)에 도착
        }
    }

    /// <summary>
    /// 이 자리(월드, 발밑)가 켜진 전조등 빛 안에서 얼마나 밝은지 (0 ~ 1, 여러 빛이 겹치면 가장 밝은 것).
    /// ignore 아래에 있는 차(자기 차)의 빛은 빼고 본다.
    /// </summary>
    public static float HeadlightLevelAt(Vector2 point, Transform ignore = null)
    {
        float best = 0f;
        foreach (RoadCar car in litCars)
        {
            if (car == null || car.carSprite == null || (ignore != null && car.transform.IsChildOf(ignore))) continue;
            Vector2 origin, direction;
            if (!car.carSprite.TryGetBeam(out origin, out direction)) continue;
            Vector2 rel = point - origin;
            float forward = Vector2.Dot(rel, direction);
            float side = rel.x * direction.y - rel.y * direction.x;
            best = Mathf.Max(best, HeadlightBeamShape.Level(forward, side));
        }
        return best;
    }

    /// <summary>이 차의 전조등이 켜져 있으면 빛이 시작하는 바닥 자리 (빛을 받는 대상이 자기 차 빛을 뺄 때 쓴다).</summary>
    public bool TryGetHeadlightOrigin(out Vector2 origin)
    {
        origin = Vector2.zero;
        if (!headlightsOn || carSprite == null) return false;
        Vector2 direction;
        return carSprite.TryGetBeam(out origin, out direction);
    }

    /// <summary>켜진 전조등 빛을 (시작 x, y, 방향 x, y)로 into에 담고 개수를 돌려준다 (셰이더에 넘길 때 쓴다).</summary>
    public static int CollectHeadlightBeams(Vector4[] into)
    {
        int count = 0;
        foreach (RoadCar car in litCars)
        {
            if (count >= into.Length) break;
            if (car == null || car.carSprite == null) continue;
            Vector2 origin, direction;
            if (!car.carSprite.TryGetBeam(out origin, out direction)) continue;
            into[count++] = new Vector4(origin.x, origin.y, direction.x, direction.y);
        }
        return count;
    }

    /// <summary>켜진 전조등 빛(ignore 차 빼고)이 이 그림 범위에 닿을 수 있을 만큼 가까운지 (빛 덧칠을 켤지 정할 때).</summary>
    public static bool AnyHeadlightNear(Bounds bounds, RoadCar ignore)
    {
        float reach = HeadlightBeamShape.Length + 0.5f;
        foreach (RoadCar car in litCars)
        {
            if (car == null || car == ignore || car.carSprite == null) continue;
            Vector2 origin, direction;
            if (!car.carSprite.TryGetBeam(out origin, out direction)) continue;
            if (bounds.SqrDistance(new Vector3(origin.x, origin.y, bounds.center.z)) < reach * reach) return true;
        }
        return false;
    }

    /// <summary>펍에 갔던 손님이 차로 돌아와 탔다: 이제 출차할 수 있다.</summary>
    public void OnPassengerReturned()
    {
        if (pubVisit != null) pubVisit.PassengerAway = false;
    }

    // ── 플레이어가 타고 내리기 (IDrivableCar) ──

    /// <summary>플레이어가 탔다: 스스로 달리는 것을 멈추고, 맡아 둔 주차칸과 교차로 자리를 내놓는다.</summary>
    public void BeginPlayerControl()
    {
        if (pubVisit != null)
        {
            pubVisit.Cancel();
            pubVisit = null;
            settings.allowReroute = true;
        }
        if (roadReturn != null)
        {
            roadReturn.Cancel();
            roadReturn = null;
        }
        driver.BeginPlayerControl();
        playerDriven = true;
        abandonedOffscreenTime = 0f;

        // 손님 차였으면 보통 차 색으로 되돌린다
        if (bodyRenderer != null) bodyRenderer.color = normalColor;
    }

    /// <summary>플레이어가 모는 동안: 다른 차들이 이 차를 볼 수 있도록 위치와 속도를 적어 둔다.</summary>
    public void OnPlayerDriving(Vector2 forward, float speed)
    {
        if (rb != null) driver.SetPose(rb.position, rb.rotation, speed);
    }

    /// <summary>
    /// 플레이어가 내렸다. 내린 자리에 따라:
    /// 주차장 안이면 통로를 따라 출구로 나가 도로에 합류한다.
    /// 도로 위(또는 바로 옆)이고 차가 차선 방향을 보고 있으면 차선으로 올라서서 원래 가려던 목적지로 간다.
    /// 도로에서 먼 곳이면 장애물을 피해 도로까지 가는 길을 찾아가서, 원래 목적지로 간다.
    /// 길이 전혀 없을 때만 그 자리에 버려진다 (다른 차들은 돌아서 가고, 화면 밖에 오래 있으면 사라진다).
    /// </summary>
    public void EndPlayerControl()
    {
        playerDriven = false;
        if (!driving || graph == null) return;

        if (rb != null) driver.SetPose(rb.position, rb.rotation, 0f);
        if (TryLeaveLot() || TryRejoinRoad() || TryReturnToRoad()) return;

        driver.Abandon();
        nextReturnTry = Time.time + returnRetrySeconds;
    }

    // 도로에서 먼 곳: 장애물을 피해 도로까지 가는 길을 찾아 출발한다 (길이 없으면 false)
    private bool TryReturnToRoad()
    {
        RoadReturn attempt = new RoadReturn(driver, graph, this, goalNode);
        if (!attempt.Begin()) return false;

        roadReturn = attempt;
        return true;
    }

    // 가까운 차선(차가 보는 방향과 같은 쪽으로 가는 차선)으로 돌아가, 거기서 갈 수 있는 출구 중 하나로 간다
    private bool TryRejoinRoad()
    {
        int lane;
        float distance, lateral;
        if (!graph.TryFindNearestLane(driver.RearAxle, driver.Forward, rejoinDistance, out lane, out distance, out lateral)) return false;

        List<int> lanes = new List<int> { lane };
        int end = graph.lanes[lane].to;
        if (end != goalNode && graph.nodes[end].kind != RoadNodeKind.Exit)
        {
            List<int> exits = graph.NodesOfKind(RoadNodeKind.Exit);
            List<int> rest = new List<int>();
            int first = Random.Range(0, Mathf.Max(1, exits.Count));

            // 원래 가려던 목적지로 갈 수 있으면 그리로, 없으면(되돌아가야 하는 방향이면) 아무 출구로나 간다
            bool found = goalNode >= 0 && RoadRoutePlanner.FindRoute(graph, end, goalNode, rest);
            if (found) lanes.AddRange(rest);
            for (int i = 0; i < exits.Count && !found; i++)
            {
                found = RoadRoutePlanner.FindRoute(graph, end, exits[(first + i) % exits.Count], rest);
                if (found) lanes.AddRange(rest);
            }
            if (!found) return false;
        }

        driver.ResumeOnLane(lanes, distance);
        return true;
    }

    // 주차장 안에서 내렸으면: 통로를 따라 출구 정지선으로 가서, 손님 차가 나갈 때와 똑같이 도로에 합류한다
    private bool TryLeaveLot()
    {
        PubParkingManager pub = PubParkingManager.Instance;
        PubLotLayout layout;
        List<Vector2> lotPath;
        float stopX;
        if (pub == null || !pub.TryGetLayout(graph, out layout)) return false;
        if (!pub.TryGetLotExitPath(driver.Position, out lotPath, out stopX) || lotPath.Count == 0) return false;
        if (Mathf.Abs(stopX - layout.exitX) > 0.2f) return false; // 나가는 통로로 이어지는 길만 쓴다

        List<Vector2> corners = new List<Vector2> { driver.RearAxle };
        corners.AddRange(lotPath);
        // 정지선에는 앞 범퍼를 맞춘다 (길은 뒷바퀴 축 기준이므로 그만큼 위에서 끝낸다)
        corners[corners.Count - 1] = new Vector2(layout.exitX, layout.exitStopY + driver.FrontFromAxle);

        // 첫 구간이 차의 앞쪽이어야 한다 (뒤돌아 있으면 따라갈 수 없다)
        if (Vector2.Dot(driver.Forward, corners[1] - corners[0]) <= 0.2f) return false;

        pubVisit = PubVisit.LeaveLot(driver, graph, layout, pub, pubRandom, corners);
        return true;
    }

    // 버려진 차: 화면 밖에 오래 있으면 사라진다 (화면 안에 있는 동안은 그대로 둔다. 플레이어가 다시 탈 수 있다)
    private void UpdateAbandoned()
    {
        Camera cam = Camera.main;
        bool visible = false;
        if (cam != null)
        {
            Vector3 view = cam.WorldToViewportPoint(transform.position);
            visible = view.x >= -0.15f && view.x <= 1.15f && view.y >= -0.15f && view.y <= 1.15f;
        }

        abandonedOffscreenTime = visible ? 0f : abandonedOffscreenTime + Time.fixedDeltaTime;
        if (abandonedOffscreenTime >= abandonedDespawnSeconds) Destroy(gameObject);
    }

    // ── 차의 눈 (IRoadSensor) ──

    private Vector2 BodySize()
    {
        if (bodyCollider == null) bodyCollider = GetComponent<BoxCollider2D>();
        if (bodyCollider == null) return new Vector2(1.5f, 2.5f);
        Vector3 scale = bodyCollider.transform.lossyScale;
        return new Vector2(bodyCollider.size.x * Mathf.Abs(scale.x), bodyCollider.size.y * Mathf.Abs(scale.y));
    }

    private static bool IsPerson(Collider2D col)
    {
        return col.CompareTag("Player") || col.CompareTag("NPC");
    }

    // 이 물체를 장애물로 볼지 (통과할 수 있는 것, 자기 자신, 차선을 정상적으로 달리는 새 방식 차는 제외)
    private bool IsObstacle(Collider2D col, bool includeLaneCars)
    {
        if (col == null || col.isTrigger || col.transform.IsChildOf(transform)) return false;

        // 주차장 안 등 차선 밖에서 천천히 움직일 때는 움직일 수 있는 것(차, 사람)만 본다.
        // 건물 같은 고정물은 따라가는 길이 이미 피해 가도록 만들어져 있고, 좁은 곳에서 고정물에 걸려 멈추면 안 된다
        if (driver.IgnoreStaticObstacles && col.attachedRigidbody == null && !IsPerson(col)) return false;
        if (includeLaneCars) return true;

        RoadCar other = col.GetComponentInParent<RoadCar>();
        return other == null || other.driver.ActsAsObstacle;
    }

    /// <summary>
    /// 차를 centers[i] 자리에 차례로 놓아 볼 때 처음으로 무언가와 닿는 순서. 사람은 더 넓은 여유(personMargin)로 본다.
    /// </summary>
    public int FirstBlockedPose(RoadDriver me, List<Vector2> centers, List<float> yaws, float margin, float personMargin,
        bool includeLaneCars, out RoadObstacle obstacle)
    {
        obstacle = default(RoadObstacle);
        Vector2 body = BodySize();
        Vector2 tight = body + Vector2.one * (2f * margin);
        Vector2 wide = body + Vector2.one * (2f * Mathf.Max(margin, personMargin));

        for (int i = 0; i < centers.Count; i++)
        {
            // 먼저 넓은 상자로 한 번만 본다. 대부분의 자리는 아무것도 없어서 여기서 끝난다
            int count = Physics2D.OverlapBox(centers[i], wide, yaws[i], ContactFilter2D.noFilter, sensorHits);
            bool solidNearby = false;
            for (int k = 0; k < count; k++)
            {
                Collider2D hit = sensorHits[k];
                if (!IsObstacle(hit, includeLaneCars)) continue;
                if (IsPerson(hit))
                {
                    if (!me.CaresAboutPerson(hit.bounds.center)) continue; // 도로를 달리는 중에 도보에 선 사람은 보지 않는다
                    obstacle = new RoadObstacle { min = hit.bounds.min, max = hit.bounds.max, isPerson = true };
                    return i;
                }
                solidNearby = true;
            }
            if (!solidNearby) continue;

            // 사람이 아닌 물체는 좁은 상자에 닿을 때만 막힌 것으로 본다
            int tightCount = Physics2D.OverlapBox(centers[i], tight, yaws[i], ContactFilter2D.noFilter, sensorTightHits);
            for (int k = 0; k < tightCount; k++)
            {
                Collider2D hit = sensorTightHits[k];
                if (!IsObstacle(hit, includeLaneCars) || IsPerson(hit)) continue;
                obstacle = new RoadObstacle { min = hit.bounds.min, max = hit.bounds.max, isPerson = false };
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// 이 네모 안에 길을 낼 수 없는 것(건물, 벽, 서 있는 차)이 없는지. 도로 밖에서 길을 찾을 때 쓴다.
    /// 사람, 작물, 달리는 차는 따지지 않는다 (가는 동안 앞을 살피며 피한다).
    /// </summary>
    public bool IsAreaFree(RoadDriver me, Vector2 center, float size)
    {
        int count = Physics2D.OverlapBox(center, new Vector2(size, size), 0f, ContactFilter2D.noFilter, sensorHits);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = sensorHits[i];
            if (hit == null || hit.isTrigger || hit.transform.IsChildOf(transform) || IsPerson(hit)) continue;

            RoadCar other = hit.GetComponentInParent<RoadCar>();
            if (other != null && !other.driver.Abandoned && !other.driver.Parked) continue; // 달리는 차는 곧 지나간다
            return false;
        }
        return true;
    }

    // ── 경적 ──

    private void HandleHonk(RoadDriver honker)
    {
        honkMarkUntil = Time.time + honkMarkSeconds;

        // 소리가 닿는 범위의 동물, 사람에게 알린다 (예: 길을 막은 거위가 비킨다)
        int count = Physics2D.OverlapCircle(transform.position, honkRadius, ContactFilter2D.noFilter, sensorHits);
        for (int i = 0; i < count; i++)
        {
            IHonkListener listener = sensorHits[i] != null ? sensorHits[i].GetComponent<IHonkListener>() : null;
            if (listener != null) listener.OnHeardHonk(transform.position);
        }
    }

    // 차 밑에 깔린 작물을 밟아 없앤다
    private void TrampleCropsUnder()
    {
        int count = Physics2D.OverlapBox(driver.Position, BodySize() * 0.85f, driver.Yaw, ContactFilter2D.noFilter, sensorHits);
        for (int i = 0; i < count; i++)
        {
            CropNode crop = sensorHits[i] != null ? sensorHits[i].GetComponent<CropNode>() : null;
            if (crop != null) crop.Trample();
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

        // 차선 밖에서 따라가는 길 (주차장 드나들기): 보라 선
        IReadOnlyList<Vector2> maneuver = driver.ManeuverPath;
        if (driver.Maneuvering && maneuver.Count > 1)
        {
            Gizmos.color = new Color(0.85f, 0.4f, 1f, 1f);
            for (int k = 1; k < maneuver.Count; k++) Gizmos.DrawLine(maneuver[k - 1], maneuver[k]);
        }

        // 돌아가는 길: 주황 선
        IReadOnlyList<Vector2> detour = driver.DetourPath;
        if (driver.Detouring && detour.Count > 1)
        {
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 1f);
            for (int k = 1; k < detour.Count; k++) Gizmos.DrawLine(detour[k - 1], detour[k]);
        }

        // 길이 막혀 서 있는 중: 차 위에 빨간 고리
        if (driver.BlockedByObstacle)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(driver.Position, 1.8f);
        }

        // 정지선에서 기다리는 중: 차 위에 노란 고리
        if (driver.WaitingAtStopLine)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(driver.Position, 1.6f);
        }
    }
}
