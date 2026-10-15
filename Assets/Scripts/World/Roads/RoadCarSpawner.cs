using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 도로 지도의 진입 지점(맵 가장자리)마다 차를 만들어 목적지로 보낸다.
/// 차마다 나갈 곳을 무작위로 정하고, 일부는 가는 길에 펍에 들르는 손님이 된다.
/// 진입 지점 앞이 막혀 있거나 도로 위의 차가 너무 많으면 만들지 않고 잠시 뒤 다시 시도한다.
/// </summary>
[RequireComponent(typeof(RoadGraph))]
public class RoadCarSpawner : MonoBehaviour
{
    [Tooltip("차의 원본 (꺼 둔 상태로 씬에 있다)")]
    [SerializeField] private GameObject carPrefab;
    [Tooltip("차 모델 목록 (그림 폴더마다 하나). 차를 만들 때마다 비율(spawnWeight)에 따라 하나를 무작위로 고른다")]
    [SerializeField] private List<RoadCarModel> carModels = new List<RoadCarModel>();

    [Header("Spawning")]
    [Tooltip("진입 지점마다 이 간격(초) 사이에서 무작위로 한 번씩 차를 만들 기회가 온다")]
    [SerializeField] private Vector2 spawnInterval = new Vector2(8f, 15f);
    [Tooltip("기회가 왔을 때 실제로 차를 만들 확률")]
    [Range(0f, 1f)] [SerializeField] private float spawnChance = 0.7f;
    [Tooltip("도로 위의 차가 이 수 이상이면 새로 만들지 않는다 (정체로 차가 계속 쌓이는 것을 막는다)")]
    [SerializeField] private int maxCars = 80;
    [Tooltip("진입 지점 앞 이 거리 안에 다른 차가 있으면 만들지 않고 잠시 뒤 다시 시도한다")]
    [SerializeField] private float spawnClearDistance = 6f;
    [Tooltip("생성이 막혔을 때 다시 시도하기까지 기다리는 시간(초)")]
    [SerializeField] private float blockedRetrySeconds = 2f;

    [Header("Pub")]
    [Tooltip("만든 차가 펍에 들르는 손님일 확률")]
    [Range(0f, 1f)] [SerializeField] private float pubChance = 0.35f;
    [Tooltip("켜면 펍 손님 차를 다른 색으로 칠한다 (어느 차가 손님인지 확인할 때 쓴다)")]
    [SerializeField] private bool tintPubCars = false;
    [SerializeField] private Color pubCarColor = new Color(0.95f, 0.6f, 0.2f);

    private RoadGraph graph;
    private readonly Dictionary<int, float> nextSpawn = new Dictionary<int, float>();
    private readonly System.Random random = new System.Random();
    private static readonly Collider2D[] spawnHits = new Collider2D[16];

    private void Awake()
    {
        graph = GetComponent<RoadGraph>();

        // 어떤 차 모델이 생성될 수 있는지 콘솔에 남긴다 (그림이 빠진 모델은 생성되지 않는다)
        List<string> usable = new List<string>();
        foreach (RoadCarModel m in carModels)
            if (m != null) usable.Add(m.name + (m.HasSprites && m.spawnWeight > 0f ? "" : " (생성 안 됨: 그림 없음 또는 비율 0)"));
        Debug.Log("[RoadCarSpawner] 차 모델 " + usable.Count + "개: " + string.Join(", ", usable));
    }

    private void Update()
    {
        if (graph == null || carPrefab == null) return;

        // 진입 지점마다 따로 시간을 재서, 때가 되면 한 대씩 만든다
        foreach (int entry in graph.NodesOfKind(RoadNodeKind.Entry))
        {
            float due;
            if (!nextSpawn.TryGetValue(entry, out due))
            {
                nextSpawn[entry] = Time.time + Random.Range(0f, spawnInterval.y); // 처음에는 진입 지점마다 엇갈리게 시작한다
                continue;
            }
            if (Time.time < due) continue;

            if (graph.Traffic.Drivers.Count >= maxCars || !IsEntryClear(entry))
            {
                nextSpawn[entry] = Time.time + blockedRetrySeconds;
                continue;
            }

            if (Random.value <= spawnChance) SpawnCarAt(entry);
            nextSpawn[entry] = Time.time + Random.Range(spawnInterval.x, spawnInterval.y);
        }
    }

    // 진입 지점 앞이 비어 있는지 (비어 있지 않으면 차가 겹쳐서 생긴다)
    private bool IsEntryClear(int entry)
    {
        IReadOnlyList<int> lanes = graph.OutgoingLanes(entry);
        if (lanes.Count > 0 && !graph.Traffic.IsLaneStartClear(lanes[0], spawnClearDistance, null, true)) return false;

        // 차선 기준으로는 안 보이는 것(플레이어가 세워 둔 차, 사람 등)이 그 자리에 있는지도 본다
        int count = Physics2D.OverlapCircle(graph.nodes[entry].position, 1.5f, ContactFilter2D.noFilter, spawnHits);
        for (int i = 0; i < count; i++)
            if (spawnHits[i] != null && !spawnHits[i].isTrigger) return false;
        return true;
    }

    private void SpawnCarAt(int entry)
    {
        List<int> exits = graph.NodesOfKind(RoadNodeKind.Exit);
        if (exits.Count == 0) return;

        // 펍 손님: 주차장 입구 앞을 지나는 경로의 목적지를 고른다
        PubParkingManager pub = PubParkingManager.Instance;
        PubLotLayout layout = default(PubLotLayout);
        int goal = -1;
        bool visitsPub = pub != null && Random.value < pubChance && pub.TryGetLayout(graph, out layout)
            && PubVisit.ChoosePubRoute(graph, layout, entry, random, out goal);

        if (!visitsPub)
        {
            // 갈 수 있는 목적지 중에서 고른다 (들어온 도로 끝으로 되돌아가는 길은 없다)
            List<int> reachable = new List<int>();
            List<int> scratch = new List<int>();
            foreach (int exit in exits)
                if (RoadRoutePlanner.FindRoute(graph, entry, exit, scratch)) reachable.Add(exit);
            if (reachable.Count == 0) return;
            goal = reachable[Random.Range(0, reachable.Count)];
        }

        GameObject carObj = Instantiate(carPrefab, graph.nodes[entry].position, Quaternion.identity);
        carObj.SetActive(true);
        RoadCarModel model = PickModel();
        if (model != null)
        {
            RoadCarSprite carSprite = carObj.GetComponentInChildren<RoadCarSprite>(true);
            if (carSprite != null) carSprite.SetModel(model);
        }
        carObj.name = "RoadCar_" + (model != null ? model.name + "_" : "") + "N" + entry + "_to_N" + goal;

        RoadCar car = carObj.GetComponent<RoadCar>();
        if (car != null && model != null) car.SetBodySize(model.bodyLength, model.bodyWidth); // 모델마다 차 크기가 다르다
        if (car == null || !car.Begin(graph, entry, goal))
        {
            Destroy(carObj);
            return;
        }

        if (visitsPub)
        {
            car.VisitPub(layout, pub, random);
            SpriteRenderer sr = carObj.GetComponentInChildren<SpriteRenderer>();
            if (tintPubCars && sr != null) sr.color = pubCarColor;
        }
    }

    /// <summary>차 모델 목록을 바꾼다 (씬을 만들 때 그림 폴더에서 읽은 모델을 넣는다)</summary>
    public void SetCarModels(IEnumerable<RoadCarModel> models)
    {
        carModels = new List<RoadCarModel>(models);
    }

    // 비율(spawnWeight)에 따라 차 모델 하나를 무작위로 고른다. 목록이 비었으면 null (원본의 그림을 그대로 쓴다)
    private RoadCarModel PickModel()
    {
        float total = 0f;
        foreach (RoadCarModel m in carModels)
            if (m != null && m.HasSprites && m.spawnWeight > 0f) total += m.spawnWeight;
        if (total <= 0f) return null;

        float pick = Random.Range(0f, total);
        RoadCarModel last = null;
        foreach (RoadCarModel m in carModels)
        {
            if (m == null || !m.HasSprites || m.spawnWeight <= 0f) continue;
            last = m;
            pick -= m.spawnWeight;
            if (pick <= 0f) return m;
        }
        return last;
    }
}
