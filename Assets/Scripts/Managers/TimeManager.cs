using System;
using UnityEngine;

public class TimeManager : MonoBehaviour
{
    public static TimeManager Instance { get; private set; }

    public int Year = 0;
    public int Month = 1;
    public int Day = 1;
    public int Hour = 6;
    public int Minute = 0;

    [SerializeField] private float realSecondsPerGameMinute = 1.0f;
    
    private float timer;

    public event Action OnMinuteChanged;
    public event Action OnHourChanged;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            // 새 게임 시작 시 시스템 날짜로 초기화 (세이브 로드 시에는 SaveManager가 덮어씀)
            System.DateTime now = System.DateTime.Now;
            Year  = now.Year;
            Month = now.Month;
            Day   = now.Day;
            Hour  = 6;
            Minute = 0;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (timer >= realSecondsPerGameMinute)
        {
            timer -= realSecondsPerGameMinute;
            
            Minute++;
            OnMinuteChanged?.Invoke();

            if (Minute >= 60)
            {
                Minute = 0;
                Hour++;
                OnHourChanged?.Invoke();

                if (Hour >= 24)
                {
                    Hour = 0;
                    Day++;

                    if (Day > 30)
                    {
                        Day = 1;
                        Month++;

                        if (Month > 12)
                        {
                            Month = 1;
                            Year++;
                        }
                    }
                }
            }
        }
    }
}
