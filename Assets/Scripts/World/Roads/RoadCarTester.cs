using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 새 방식 차(RoadCar)를 시험하는 도구. 차 주행을 새로 만드는 동안에만 쓴다.
/// F6: 예전 방식 차의 생성을 끄고 켠다 (끄면 도로가 비어서 새 차만 볼 수 있다).
/// F7: 새 방식 차 한 대를 아무 진입 지점에나 만들어, 아무 목적지로나 보낸다.
/// </summary>
public class RoadCarTester : MonoBehaviour
{
    [Tooltip("새 방식 차의 원본 (꺼 둔 상태로 씬에 있다)")]
    [SerializeField] private GameObject carPrefab;
    [SerializeField] private KeyCode toggleOldTrafficKey = KeyCode.F6;
    [SerializeField] private KeyCode spawnKey = KeyCode.F7;
    [Tooltip("화면 왼쪽 아래에 시험용 단축키 안내를 띄운다")]
    [SerializeField] private bool showHelp = true;

    private RoadGraph graph;
    private bool oldTrafficOn = true;
    private string lastSpawn = string.Empty;
    private GUIStyle helpStyle;

    private void Awake()
    {
        graph = GetComponent<RoadGraph>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleOldTrafficKey)) SetOldTraffic(!oldTrafficOn);
        if (Input.GetKeyDown(spawnKey)) SpawnCar();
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

        int entry = entries[Random.Range(0, entries.Count)];

        // 갈 수 있는 목적지 중에서 고른다 (들어온 도로 끝으로 되돌아가는 길은 없다)
        List<int> reachable = new List<int>();
        List<int> scratch = new List<int>();
        foreach (int exit in exits)
            if (RoadRoutePlanner.FindRoute(graph, entry, exit, scratch)) reachable.Add(exit);
        if (reachable.Count == 0) return;
        int goal = reachable[Random.Range(0, reachable.Count)];

        GameObject carObj = Instantiate(carPrefab, graph.nodes[entry].position, Quaternion.identity);
        carObj.name = "RoadCar_N" + entry + "_to_N" + goal;
        carObj.SetActive(true);

        RoadCar car = carObj.GetComponent<RoadCar>();
        if (car == null || !car.Begin(graph, entry, goal))
        {
            Destroy(carObj);
            return;
        }
        lastSpawn = "N" + entry + " → N" + goal;
    }

    private void OnGUI()
    {
        if (!showHelp) return;

        if (helpStyle == null) helpStyle = new GUIStyle(GUI.skin.label);
        helpStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(15f * Screen.height / 1080f));
        helpStyle.normal.textColor = Color.white;

        string text = "[도로 지도 시험]  " + toggleOldTrafficKey + ": 예전 차 생성 " + (oldTrafficOn ? "켜짐" : "꺼짐")
            + "   " + spawnKey + ": 새 방식 차 생성" + (lastSpawn.Length > 0 ? "   (마지막: " + lastSpawn + ")" : string.Empty);
        float height = helpStyle.fontSize * 1.8f;
        GUI.Label(new Rect(12f, Screen.height - height - 6f, Screen.width - 24f, height), text, helpStyle);
    }
}
