using UnityEngine;
using System.Collections.Generic;

public class IntersectionManager : MonoBehaviour
{
    public static IntersectionManager Instance;

    private List<CarAI> waitingCars = new List<CarAI>();
    public CarAI currentCar = null;

    private Vector2 intersectionCenter = new Vector2(0.5f, 0.5f);
    private float clearDistance = 7.5f; 
    private float currentCarTimer = 0f;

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

    void Update()
    {
        if (currentCar != null)
        {
            currentCarTimer += Time.deltaTime;
            float dist = Vector2.Distance(currentCar.transform.position, intersectionCenter);
            
            if (!currentCar.gameObject.activeInHierarchy || dist > clearDistance || currentCarTimer > 5.0f)
            {
                currentCar = null;
            }
        }

        if (currentCar == null && waitingCars.Count > 0)
        {
            List<CarAI> readyCars = new List<CarAI>();
            float maxWaitTime = 0f;

            foreach (var car in waitingCars)
            {
                if (car != null && car.waitTimer >= 0.5f)
                {
                    readyCars.Add(car);
                    if (car.waitTimer > maxWaitTime)
                    {
                        maxWaitTime = car.waitTimer;
                    }
                }
            }

            if (readyCars.Count > 0)
            {
                List<CarAI> topCandidates = new List<CarAI>();
                foreach (var car in readyCars)
                {
                    if (maxWaitTime - car.waitTimer <= 0.15f)
                    {
                        topCandidates.Add(car);
                    }
                }

                int index = Random.Range(0, topCandidates.Count);
                CarAI pickedCar = topCandidates[index];
                
                waitingCars.Remove(pickedCar);
                currentCar = pickedCar;
                currentCarTimer = 0f; 
                pickedCar.GiveRightOfWay();
            }
        }

        waitingCars.RemoveAll(car => car == null || !car.gameObject.activeInHierarchy);
    }
}
