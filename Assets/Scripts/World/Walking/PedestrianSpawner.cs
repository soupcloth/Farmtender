using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 보행 지도의 맵 끝마다 행인을 만들어 다른 맵 끝으로 보낸다 (차 생성기의 사람용).
/// 일부는 펍 손님이 되어 펍 정문에 들렀다가 간다.
/// </summary>
[RequireComponent(typeof(WalkGraph))]
public class PedestrianSpawner : MonoBehaviour
{
    [Header("Spawning")]
    [Tooltip("맵 끝마다 이 간격(초) 사이에서 무작위로 한 번씩 행인을 만들 기회가 온다")]
    [SerializeField] private Vector2 spawnInterval = new Vector2(6f, 14f);
    [Tooltip("기회가 왔을 때 실제로 만들 확률")]
    [Range(0f, 1f)] [SerializeField] private float spawnChance = 0.7f;
    [Tooltip("맵 위의 행인이 이 수 이상이면 새로 만들지 않는다")]
    [SerializeField] private int maxPedestrians = 30;
    [Tooltip("걷는 속도 (칸/초, 최소~최대)")]
    [SerializeField] private Vector2 walkSpeed = new Vector2(1.3f, 1.9f);

    [Header("Pub")]
    [Tooltip("만든 행인이 펍 손님이 될 확률 (펍 정문에 들렀다가 간다)")]
    [Range(0f, 1f)] [SerializeField] private float pubChance = 0.2f;

    [Header("Look")]
    [Tooltip("행인 모습 (사람 그림이 없을 때 쓰는 임시 네모)")]
    [SerializeField] private Sprite bodySprite;
    [Tooltip("사람 그림 (체형마다 하나, 행인마다 무작위로 고르고 색도 무작위로 칠한다)")]
    [SerializeField] private PersonArt[] personArts;

    private WalkGraph graph;
    private readonly Dictionary<int, float> nextSpawn = new Dictionary<int, float>();

    private void Awake()
    {
        graph = GetComponent<WalkGraph>();
    }

    private void Update()
    {
        if (graph == null) return;

        foreach (int entry in graph.NodesOfKind(WalkNodeKind.End))
        {
            float due;
            if (!nextSpawn.TryGetValue(entry, out due))
            {
                nextSpawn[entry] = Time.time + Random.Range(0f, spawnInterval.y); // 처음에는 맵 끝마다 엇갈리게 시작한다
                continue;
            }
            if (Time.time < due) continue;
            nextSpawn[entry] = Time.time + Random.Range(spawnInterval.x, spawnInterval.y);

            if (Pedestrian.Count >= maxPedestrians || Random.value > spawnChance) continue;
            Spawn(entry);
        }
    }

    private void Spawn(int entry)
    {
        // 나갈 맵 끝: 들어온 곳이 아닌 곳 중에서
        List<int> ends = graph.NodesOfKind(WalkNodeKind.End);
        ends.Remove(entry);
        if (ends.Count == 0) return;
        int exit = ends[Random.Range(0, ends.Count)];

        // 손님이면 먼저 펍 정문으로
        List<int> doors = graph.NodesOfKind(WalkNodeKind.PubDoor);
        bool toPub = doors.Count > 0 && PubCustomerManager.Instance != null && Random.value < pubChance;
        int goal = toPub ? doors[Random.Range(0, doors.Count)] : exit;

        List<int> route = new List<int>();
        if (!graph.FindRoute(entry, goal, route) || route.Count < 2) return;

        GameObject obj = new GameObject(toPub ? "Pedestrian_Customer" : "Pedestrian");
        obj.tag = "NPC"; // 차들이 사람으로 알아보고 선다
        Pedestrian walker = obj.AddComponent<Pedestrian>();
        PersonArt art = personArts != null && personArts.Length > 0 ? personArts[Random.Range(0, personArts.Length)] : null;
        walker.Init(graph, route, exit, toPub, bodySprite, Random.Range(walkSpeed.x, walkSpeed.y), art);
    }
}
