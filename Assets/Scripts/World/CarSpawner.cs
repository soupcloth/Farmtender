using UnityEngine;

public class CarSpawner : MonoBehaviour
{
    [Header("Spawner Settings")]
    public GameObject carPrefab;
    public Vector2 spawnDirection;
    public float minSpawnInterval = 4f;
    public float maxSpawnInterval = 10f;

    private float timer = 0f;
    private float nextSpawnTime = 0f;

    void Start()
    {
        SetNextSpawnTime();
        // 시작하자마자 하나 생성해보기 위해 타이머를 앞당김
        timer = nextSpawnTime - 1f;
    }

    void Update()
    {
        if (carPrefab == null) return;

        timer += Time.deltaTime;
        if (timer >= nextSpawnTime)
        {
            SpawnCar();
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
        car.SetActive(true); // 혹시 원본(프리팹)이 비활성화 상태였다면 활성화

        CarAI ai = car.GetComponent<CarAI>();
        if (ai != null)
        {
            ai.currentDirection = spawnDirection;
            
            // 방향에 맞게 자동차(스프라이트) 회전 
            // 2D에서 스프라이트가 기본적으로 위(Up)를 보고 있다고 가정
            float angle = Mathf.Atan2(spawnDirection.y, spawnDirection.x) * Mathf.Rad2Deg;
            car.transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
        }
    }
}
