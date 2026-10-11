using UnityEngine;

public class CarSpawner : MonoBehaviour
{
    [Header("Spawner Settings")]
    public GameObject carPrefab;
    public Vector2 spawnDirection;
    public float minSpawnInterval = 8f;
    public float maxSpawnInterval = 15f;

    [Header("Limits")]
    [Tooltip("맵 전체의 차량이 이 수 이상이면 새로 만들지 않는다 (정체로 차가 계속 쌓이는 것을 막는다)")]
    public int maxActiveCars = 80;
    [Tooltip("생성 지점 주변 이 반경 안에 다른 차가 있으면 이번에는 만들지 않고 잠시 뒤 다시 시도한다")]
    public float spawnClearRadius = 1.2f; // 옆 차선(2.5 떨어짐)을 지나가는 차는 걸리지 않을 만큼만
    [Tooltip("생성이 막혔을 때 다시 시도하기까지 기다리는 시간(초)")]
    public float blockedRetrySeconds = 2f;

    // 지금 살아 있는 차량 수 (모든 스포너가 함께 센다)
    private static int activeCarCount;
    private static readonly Collider2D[] spawnCheckBuffer = new Collider2D[16];

    private float timer = 0f;
    private float nextSpawnTime = 0f;

    void Start()
    {
        SetNextSpawnTime();
        timer = Random.Range(0f, nextSpawnTime);
    }

    void Update()
    {
        if (carPrefab == null) return;

        timer += Time.deltaTime;
        if (timer >= nextSpawnTime)
        {
            // 차가 너무 많거나 생성 지점이 막혀 있으면 이번에는 건너뛰고 조금 뒤에 다시 시도한다
            if (activeCarCount >= maxActiveCars || IsSpawnPointBlocked())
            {
                timer = 0f;
                nextSpawnTime = blockedRetrySeconds;
                return;
            }

            if (Random.value <= 0.7f)
            {
                SpawnCar();
            }
            
            timer = 0f;
            SetNextSpawnTime();
        }
    }

    private bool IsSpawnPointBlocked()
    {
        if (spawnClearRadius <= 0f) return false;

        int count = Physics2D.OverlapCircle(transform.position, spawnClearRadius, ContactFilter2D.noFilter, spawnCheckBuffer);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = spawnCheckBuffer[i];
            if (hit != null && hit.GetComponentInParent<CarAI>() != null) return true;
        }
        return false;
    }

    /// <summary>차량이 생기거나 사라질 때 호출해 전체 차량 수를 맞춘다 (SpawnedCarCounter가 부른다).</summary>
    public static void NotifyCarCount(int delta)
    {
        activeCarCount = Mathf.Max(0, activeCarCount + delta);
    }

    // 플레이 모드를 다시 시작할 때(도메인 리로드를 꺼 둔 경우 포함) 집계를 0에서 시작한다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCarCount()
    {
        activeCarCount = 0;
    }

    void SetNextSpawnTime()
    {
        nextSpawnTime = Random.Range(minSpawnInterval, maxSpawnInterval);
    }

    void SpawnCar()
    {
        GameObject car = Instantiate(carPrefab, transform.position, Quaternion.identity);
        car.SetActive(true);
        car.AddComponent<SpawnedCarCounter>(); // 사라질 때 차량 수를 줄인다 (CarAI는 건드리지 않는다)
        CarAI ai = car.GetComponent<CarAI>();
        if (ai != null)
        {
            ai.spawnDirection = spawnDirection;
            ai.currentDirection = spawnDirection;
            
            float r = Random.value;
            if (r < 0.6f) ai.intent = TurnIntent.Straight;
            else if (r < 0.85f) ai.intent = TurnIntent.TurnRight;
            else ai.intent = TurnIntent.TurnLeft;

            float angle = Mathf.Atan2(spawnDirection.y, spawnDirection.x) * Mathf.Rad2Deg;
            car.transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
        }
    }
}
