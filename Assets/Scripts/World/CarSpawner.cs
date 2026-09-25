using UnityEngine;

public class CarSpawner : MonoBehaviour
{
    [Header("Spawner Settings")]
    public GameObject carPrefab;
    public Vector2 spawnDirection;
    public float minSpawnInterval = 8f;
    public float maxSpawnInterval = 15f;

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
            if (Random.value <= 0.7f)
            {
                SpawnCar();
            }
            
            timer = 0f;
            SetNextSpawnTime();
        }
    }

    void SetNextSpawnTime()
    {
        nextSpawnTime = Random.Range(minSpawnInterval, maxSpawnInterval);
    }

    void SpawnCar()
    {
        GameObject car = Instantiate(carPrefab, transform.position, Quaternion.identity);
        car.SetActive(true);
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
