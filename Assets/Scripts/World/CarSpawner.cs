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
        // 4개 차선이 동시에 똑같이 첫 차를 생성하는 것을 막기 위해, 
        // 시작 타이머를 완전 랜덤하게 흩뿌려줍니다. (첫 웨이브부터 엇갈리게 됨)
        timer = Random.Range(0f, nextSpawnTime);
    }

    void Update()
    {
        if (carPrefab == null) return;

        timer += Time.deltaTime;
        if (timer >= nextSpawnTime)
        {
            // 70% 확률로만 차량을 생성하고, 30% 확률로는 그냥 턴을 넘깁니다. 
            // (차량이 몰렸다가 안 왔다가 하는 더 유기적인 교통 흐름 생성)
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
