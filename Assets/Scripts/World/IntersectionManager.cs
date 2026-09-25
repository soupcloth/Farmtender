using UnityEngine;
using System.Collections.Generic;

public class IntersectionManager : MonoBehaviour
{
    public static IntersectionManager Instance;

    private List<CarAI> waitingCars = new List<CarAI>();
    public List<CarAI> activeCars = new List<CarAI>(); 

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
            List<CarAI> readyCars = new List<CarAI>();
            foreach (var car in waitingCars)
            {
                if (car != null && car.waitTimer >= 0.5f)
                {
                    readyCars.Add(car);
                }
            }

            if (readyCars.Count > 0)
            {
                // 대기 시간 기준 정렬 (가장 오래 기다린 차 우선 배정)
                readyCars.Sort((a, b) => b.waitTimer.CompareTo(a.waitTimer));

                foreach (var car in readyCars)
                {
                    if (CanEnterIntersection(car))
                    {
                        waitingCars.Remove(car);
                        activeCars.Add(car);
                        car.GiveRightOfWay();
                        break; // 1프레임당 1대씩만 순차 진입 (안정성)
                    }
                }
            }
        }
    }

    private bool CanEnterIntersection(CarAI car)
    {
        if (activeCars.Count == 0) return true;

        foreach (var active in activeCars)
        {
            if (active == car) continue;

            // 같은 방향 앞차가 교차로 내에 있으면 진입 대기 (안전 거리 확보)
            if (active.spawnDirection == car.spawnDirection)
            {
                if (Vector2.Distance(active.transform.position, car.transform.position) < 4.0f) return false;
            }

            Vector2 activeOrigin = active.spawnDirection;
            Vector2 activeExit = GetExitDirection(active.spawnDirection, active.intent);
            Vector2 myOrigin = car.spawnDirection;
            Vector2 myExit = GetExitDirection(car.spawnDirection, car.intent);

            // 목적지 출구가 겹치면 충돌 위험 높음
            if (myExit == activeExit) return false;

            Vector2 opposite = -myOrigin;
            Vector2 leftCross = new Vector2(myOrigin.y, -myOrigin.x); // 내 기준 왼쪽에서 오는 차량(진행방향 우측)

            if (car.intent == TurnIntent.TurnRight)
            {
                // 우회전: 교차 차량(왼쪽에서 달려와 직진하는 차) 주의
                if (activeOrigin == leftCross) return false;
            }
            else if (car.intent == TurnIntent.TurnLeft)
            {
                // 좌회전: 맞은편 직진/우회전 최우선 양보
                if (activeOrigin == opposite && (active.intent == TurnIntent.Straight || active.intent == TurnIntent.TurnRight)) return false;
                
                // 횡단 차량(Cross traffic) 체크
                if (activeOrigin != opposite && activeOrigin != myOrigin)
                {
                    // 횡단 차량이 우회전 중이고, 내 목적지와 겹치지 않는다면 충돌하지 않으므로 통과 허용!
                    if (active.intent == TurnIntent.TurnRight && activeExit != myExit)
                    {
                        // 동시 진입 허용 (효율성 증가)
                    }
                    else
                    {
                        return false;
                    }
                }
            }
            else // Straight (직진)
            {
                // 직진: 맞은편 좌회전 주의 및 횡단 차량 주의
                if (activeOrigin == opposite && active.intent == TurnIntent.TurnLeft) return false;
                if (activeOrigin != opposite && activeOrigin != myOrigin) return false;
            }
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
