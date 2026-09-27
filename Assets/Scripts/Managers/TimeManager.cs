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
            ResetToNow();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// 새 게임 시작 시 시스템 날짜로 초기화합니다 (세이브 로드 시에는 SaveManager가 덮어씀).
    /// [Fix - 메인메뉴 나가기 대응] TimeManager도 DontDestroyOnLoad 싱글턴이라
    /// "메인메뉴로 나가기" 후 "새 게임"을 다시 눌러도 Awake()가 재실행되지 않아
    /// 이전 플레이의 시간이 그대로 남아있었다. MainMenuController가 새 게임을
    /// 시작할 때 이 메서드를 직접 호출해 시간을 리셋할 수 있도록 공개 메서드로 분리.
    /// </summary>
    public void ResetToNow()
    {
        System.DateTime now = System.DateTime.Now;
        Year  = now.Year;
        Month = now.Month;
        Day   = now.Day;
        Hour  = 6;
        Minute = 0;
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
