using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 새 방식 차(RoadCar)를 시험하는 도구. 차 주행을 새로 만드는 동안에만 쓴다.
/// F5: 새 방식 차를 모든 진입 지점에서 자동으로 계속 만든다 (켜고 끄기).
/// F6: 예전 방식 차의 생성을 끄고 켠다 (끄면 도로가 비어서 새 차만 볼 수 있다).
/// F7: 새 방식 차 한 대를 아무 진입 지점에나 만들어, 아무 목적지로나 보낸다.
/// </summary>
public class RoadCarTester : MonoBehaviour
{
    [Tooltip("새 방식 차의 원본 (꺼 둔 상태로 씬에 있다)")]
    [SerializeField] private GameObject carPrefab;
    [SerializeField] private KeyCode toggleAutoSpawnKey = KeyCode.F5;
    [SerializeField] private KeyCode toggleOldTrafficKey = KeyCode.F6;
    [SerializeField] private KeyCode spawnKey = KeyCode.F7;
    [Tooltip("화면 왼쪽 아래에 시험용 단축키 안내를 띄운다")]
    [SerializeField] private bool showHelp = true;

    [Header("Auto Spawn (F5)")]
    [Tooltip("자동 생성: 진입 지점마다 이 간격(초) 사이에서 무작위로 한 대씩 만든다")]
    [SerializeField] private Vector2 autoSpawnInterval = new Vector2(8f, 15f);
    [Tooltip("진입 지점 앞 이 거리 안에 다른 차가 있으면 만들지 않고 잠시 뒤 다시 시도한다")]
    [SerializeField] private float spawnClearDistance = 6f;

    [Header("Pub")]
    [Tooltip("만든 차가 펍에 들르는 손님일 확률")]
    [Range(0f, 1f)] [SerializeField] private float pubChance = 0.3f;
    [Tooltip("펍 손님 차의 색 (보통 차와 구분된다)")]
    [SerializeField] private Color pubCarColor = new Color(0.95f, 0.6f, 0.2f);

    private readonly System.Random random = new System.Random();

    private RoadGraph graph;
    private bool autoSpawnOn;
    private readonly Dictionary<int, float> nextAutoSpawn = new Dictionary<int, float>();
    private bool oldTrafficOn = true;
    private string lastSpawn = string.Empty;
    private GUIStyle helpStyle;

    private void Awake()
    {
        graph = GetComponent<RoadGraph>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleAutoSpawnKey))
        {
            autoSpawnOn = !autoSpawnOn;
            nextAutoSpawn.Clear();
        }
        if (Input.GetKeyDown(toggleOldTrafficKey)) SetOldTraffic(!oldTrafficOn);
        if (Input.GetKeyDown(spawnKey)) SpawnCar();
        if (autoSpawnOn) UpdateAutoSpawn();
    }

    // 진입 지점마다 따로 시간을 재서, 때가 되면 한 대씩 만든다
    private void UpdateAutoSpawn()
    {
        if (graph == null) return;

        foreach (int entry in graph.NodesOfKind(RoadNodeKind.Entry))
        {
            float due;
            if (!nextAutoSpawn.TryGetValue(entry, out due))
            {
                nextAutoSpawn[entry] = Time.time + Random.Range(0f, autoSpawnInterval.y);
                continue;
            }
            if (Time.time < due) continue;

            bool made = SpawnCarAt(entry);
            nextAutoSpawn[entry] = Time.time + (made ? Random.Range(autoSpawnInterval.x, autoSpawnInterval.y) : 1f);
        }
    }

    // 진입 지점 앞이 비어 있는지 (비어 있지 않으면 차가 겹쳐서 생긴다)
    private bool IsEntryClear(int entry)
    {
        IReadOnlyList<int> lanes = graph.OutgoingLanes(entry);
        return lanes.Count == 0 || graph.Traffic.IsLaneStartClear(lanes[0], spawnClearDistance, null, true);
    }

    // 예전 방식 차의 생성기를 끄거나 켠다 (이미 달리는 차는 그대로 두면 알아서 맵 밖으로 나간다)
    private void SetOldTraffic(bool on)
    {
        oldTrafficOn = on;
        foreach (CarSpawner spawner in FindObjectsByType<CarSpawner>(FindObjectsInactive.Include))
            spawner.enabled = on;
    }

    private void SpawnCar()
    {
        if (graph == null || carPrefab == null) return;

        List<int> entries = graph.NodesOfKind(RoadNodeKind.Entry);
        List<int> exits = graph.NodesOfKind(RoadNodeKind.Exit);
        if (entries.Count == 0 || exits.Count == 0) return;

        // 앞이 비어 있는 진입 지점 중에서 고른다
        List<int> clear = new List<int>();
        foreach (int candidate in entries)
            if (IsEntryClear(candidate)) clear.Add(candidate);
        if (clear.Count > 0) SpawnCarAt(clear[Random.Range(0, clear.Count)]);
    }

    // 이 진입 지점에 차 한 대를 만들어 아무 목적지로나 보낸다. 만들었으면 true
    private bool SpawnCarAt(int entry)
    {
        if (graph == null || carPrefab == null || !IsEntryClear(entry)) return false;
        List<int> exits = graph.NodesOfKind(RoadNodeKind.Exit);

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
            if (reachable.Count == 0) return false;
            goal = reachable[Random.Range(0, reachable.Count)];
        }

        GameObject carObj = Instantiate(carPrefab, graph.nodes[entry].position, Quaternion.identity);
        carObj.name = "RoadCar_N" + entry + "_to_N" + goal;
        carObj.SetActive(true);

        RoadCar car = carObj.GetComponent<RoadCar>();
        if (car == null || !car.Begin(graph, entry, goal))
        {
            Destroy(carObj);
            return false;
        }
        if (visitsPub)
        {
            car.VisitPub(layout, pub, random);
            SpriteRenderer sr = carObj.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = pubCarColor;
        }
        lastSpawn = "N" + entry + " → N" + goal + (visitsPub ? " (펍 손님)" : string.Empty);
        return true;
    }

    private void OnGUI()
    {
        if (!showHelp) return;

        if (helpStyle == null) helpStyle = new GUIStyle(GUI.skin.label);
        helpStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(15f * Screen.height / 1080f));
        helpStyle.normal.textColor = Color.white;

        string text = "[도로 지도 시험]  " + toggleAutoSpawnKey + ": 새 방식 차 자동 생성 " + (autoSpawnOn ? "켜짐" : "꺼짐")
            + "   " + toggleOldTrafficKey + ": 예전 차 생성 " + (oldTrafficOn ? "켜짐" : "꺼짐")
            + "   " + spawnKey + ": 새 방식 차 생성" + (lastSpawn.Length > 0 ? "   (마지막: " + lastSpawn + ")" : string.Empty);
        float height = helpStyle.fontSize * 1.8f;
        GUI.Label(new Rect(12f, Screen.height - height - 6f, Screen.width - 24f, height), text, helpStyle);
    }
}
