using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody2D))]
public class CarAI : MonoBehaviour
{
    [Header("Car Settings")]
    public float maxSpeed = 7f;
    public float acceleration = 10f;
    public float deceleration = 15f;
    public float detectionDistance = 5f;
    public Vector2 currentDirection = Vector2.up;

    public bool isWaitingAtIntersection = false;
    public bool isReadyToCross = false;
    private float stopTimer = 0f;
    private bool hasCrossed = false; // 한 번 교차로를 지나가면 다시 정지하지 않음

    private Rigidbody2D rb;
    private float currentSpeed = 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    public void GiveRightOfWay()
    {
        isWaitingAtIntersection = false;
        isReadyToCross = false;
        hasCrossed = true; 
    }

    void OnTriggerEnter2D(Collider2D col)
    {
        StopLine line = col.GetComponent<StopLine>();
        if (line != null && !hasCrossed && !isWaitingAtIntersection)
        {
            isWaitingAtIntersection = true;
            stopTimer = 2.0f; // 2초 대기
            line.manager.RegisterCar(this);
        }
    }

    void FixedUpdate()
    {
        // 2초 정지 로직
        if (isWaitingAtIntersection && !isReadyToCross)
        {
            stopTimer -= Time.fixedDeltaTime;
            if (stopTimer <= 0f)
            {
                isReadyToCross = true; // 2초가 지나면 출발 준비 완료
            }
        }

        bool shouldStop = false;

        // 전방 차량/보행자 감지 (교차로 안에서도 앞차가 있으면 멈춰야 함)
        Vector2 rightVector = new Vector2(currentDirection.y, -currentDirection.x); 
        Vector2[] origins = {
            (Vector2)transform.position,
            (Vector2)transform.position + rightVector * 0.6f,
            (Vector2)transform.position - rightVector * 0.6f
        };

        foreach (Vector2 origin in origins)
        {
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, currentDirection, detectionDistance);
            
            foreach (var hit in hits)
            {
                if (hit.collider != null && hit.collider.gameObject != gameObject)
                {
                    if (hit.collider.isTrigger) continue;

                    if (hit.collider.CompareTag("Player") || hit.collider.CompareTag("NPC") || hit.collider.GetComponent<CarAI>() != null)
                    {
                        shouldStop = true;
                        break;
                    }
                }
            }
            if (shouldStop) break;
        }

        // 장애물이 있거나, 교차로에서 아직 대기 중이면 정지
        float targetSpeed = (shouldStop || isWaitingAtIntersection) ? 0f : maxSpeed;
        float accel = (targetSpeed < currentSpeed) ? deceleration : acceleration;
        
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * Time.fixedDeltaTime);
        rb.linearVelocity = currentDirection * currentSpeed;

        if (Mathf.Abs(transform.position.x) > 50f || Mathf.Abs(transform.position.y) > 50f)
        {
            Destroy(gameObject);
        }
    }
}

public class IntersectionManager : MonoBehaviour
{
    private List<CarAI> waitingCars = new List<CarAI>();
    public CarAI currentCar = null;

    // 교차로 통과 판정을 위한 바운딩 박스 (중심 0.5, 0.5 / 크기 8x8)
    public Bounds intersectionBounds = new Bounds(new Vector3(0.5f, 0.5f, 0f), new Vector3(8f, 8f, 10f));

    public void RegisterCar(CarAI car)
    {
        if (!waitingCars.Contains(car))
        {
            waitingCars.Add(car);
        }
    }

    void Update()
    {
        // 1. 현재 교차로를 통과 중인 차가 완전히 빠져나갔는지 검사
        if (currentCar != null)
        {
            // 차가 삭제되었거나, 교차로 바운더리를 완전히 벗어나면 교차로가 비었다고 판정
            if (!currentCar.gameObject.activeInHierarchy || !intersectionBounds.Contains(currentCar.transform.position))
            {
                currentCar = null;
            }
        }

        // 2. 교차로가 비어있고 대기 중인 차가 있다면
        if (currentCar == null && waitingCars.Count > 0)
        {
            // 2초 정지를 모두 마친(출발 준비가 된) 차들만 모음
            List<CarAI> readyCars = new List<CarAI>();
            foreach (var car in waitingCars)
            {
                if (car != null && car.isReadyToCross)
                {
                    readyCars.Add(car);
                }
            }

            // 준비된 차가 있다면
            if (readyCars.Count > 0)
            {
                // 먼저 온 차가 먼저 준비가 끝남. 
                // 단, 동시에 도착해서 동시에 준비가 끝난 차가 여러 대면 랜덤으로 하나를 선택
                int index = Random.Range(0, readyCars.Count);
                CarAI pickedCar = readyCars[index];
                
                waitingCars.Remove(pickedCar);
                currentCar = pickedCar;
                pickedCar.GiveRightOfWay();
            }
        }

        // 삭제된 객체 정리
        waitingCars.RemoveAll(car => car == null || !car.gameObject.activeInHierarchy);
    }
}

public class StopLine : MonoBehaviour
{
    public IntersectionManager manager;
}
