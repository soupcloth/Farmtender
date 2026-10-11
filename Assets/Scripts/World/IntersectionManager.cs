using UnityEngine;
using System.Collections.Generic;

public class IntersectionManager : MonoBehaviour
{
    public static IntersectionManager Instance;

    private List<CarAI> waitingCars = new List<CarAI>();
    public List<CarAI> activeCars = new List<CarAI>(); 
    private readonly List<CarAI> readyCars = new List<CarAI>(); // 통행권 판정용 임시 목록 (재사용)

    private Vector2 intersectionCenter = new Vector2(0.5f, 0.5f);
    private float clearDistance = 7.5f; 

    void Awake()
    {
        Instance = this;
    }

    public void RegisterCar(CarAI car)
    {
        if (!waitingCars.Contains(car))
        {
            waitingCars.Add(car);
        }
    }

    /// <summary>대기열/통과 중 목록에서 차량을 완전히 제거한다 (플레이어가 차를 탈취했을 때 등).</summary>
    public void UnregisterCar(CarAI car)
    {
        waitingCars.Remove(car);
        activeCars.Remove(car);
    }

    public void NotifyCarCleared(CarAI car)
    {
        if (activeCars.Contains(car))
        {
            activeCars.Remove(car);
        }
    }

    void Update()
    {
        // 이미 지나갔거나 삭제된 차량 제거 (Occupied 해제)
        for (int i = activeCars.Count - 1; i >= 0; i--)
        {
            if (activeCars[i] == null || !activeCars[i].gameObject.activeInHierarchy || Vector2.Distance(activeCars[i].transform.position, intersectionCenter) > clearDistance)
            {
                activeCars.RemoveAt(i);
            }
        }

        waitingCars.RemoveAll(car => car == null || !car.gameObject.activeInHierarchy);

        if (waitingCars.Count > 0)
        {
            // 매 프레임 새 목록을 만들지 않고 하나를 계속 재사용한다
            readyCars.Clear();
            foreach (var car in waitingCars)
            {
                if (car != null && car.waitTimer >= 0.8f) // 정지선에서 최소 0.8초 동안 확실히 정지 대기 후 통행권 판정
                {
                    readyCars.Add(car);
                }
            }

            if (readyCars.Count > 0)
            {
                // 대기 시간 기준 정렬 (가장 오래 기다린 차 우선 배정)
                readyCars.Sort((a, b) => b.waitTimer.CompareTo(a.waitTimer));

                for (int i = 0; i < readyCars.Count; i++)
                {
                    CarAI car = readyCars[i];
                    if (CanEnterIntersection(car))
                    {
                        waitingCars.Remove(car);
                        activeCars.Add(car);
                        car.GiveRightOfWay();

                        // [규칙 A: 회전 차량 독점] 회전 차량이 진입했다면 단독 통과이므로 즉시 이번 프레임 탐색 종료
                        if (car.intent != TurnIntent.Straight)
                        {
                            break; 
                        }
                    }
                }
            }
        }
    }

    private bool CanEnterIntersection(CarAI car)
    {
        // [규칙 A: 회전 차량 독점]
        // 회전(TurnLeft 또는 TurnRight)하려는 차량은 교차로 내부가 완전히 비어있을 때만 진입 가능
        if (car.intent != TurnIntent.Straight)
        {
            return activeCars.Count == 0;
        }

        // [규칙 B: 직진 차량 동시 통과]
        // 직진 차량은 교차로가 비어있으면 즉시 진입 가능
        if (activeCars.Count == 0) return true;

        // 교차로 내부에 이미 주행 중인 차량이 있는 경우:
        // 주행 중인 모든 차량이 '직진(Straight)'이고 '정반대 맞은편(-spawnDirection)'에서 온 경우에만 동시 진입 허용
        foreach (var active in activeCars)
        {
            if (active == car || active == null) continue;

            // 이미 회전 중인 차량이 교차로에 있다면 진입 불가
            if (active.intent != TurnIntent.Straight) return false;

            // 마주 보는 반대편 직진 차량이 아니라면(예: 측면 교차로에서 온 직진차 등) 충돌 위험으로 진입 불가
            if (active.spawnDirection != -car.spawnDirection) return false;
        }

        return true;
    }

    private Vector2 GetExitDirection(Vector2 origin, TurnIntent intent)
    {
        if (intent == TurnIntent.Straight) return origin;
        if (intent == TurnIntent.TurnRight) return new Vector2(origin.y, -origin.x);
        if (intent == TurnIntent.TurnLeft) return new Vector2(-origin.y, origin.x);
        return origin;
    }
}
