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

    // 게임을 시작한 뒤 흐른 게임 시간(분)의 누적값. 달력(연/월/일)과 달리 항상 일정하게 늘기만 해서,
    // 양조처럼 "언제 끝나는지"를 기록하는 타이머의 기준 시계로 쓴다. 시간 배속(F8)도 그대로 반영된다.
    private double elapsedMinutes;

    /// <summary>누적 게임 시간(분). 분과 분 사이도 부드럽게 이어지도록 소수 부분을 포함한다.</summary>
    public double ElapsedGameMinutes =>
        elapsedMinutes + (realSecondsPerGameMinute > 0f ? Mathf.Clamp01(timer / realSecondsPerGameMinute) : 0f);

    /// <summary>저장된 누적 게임 시간으로 되돌린다 (불러오기용).</summary>
    public void SetElapsedGameMinutes(double minutes)
    {
        elapsedMinutes = minutes < 0 ? 0 : System.Math.Floor(minutes);
        timer = 0f;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 테스트용 시간 가속 (F8로 순환): 1배 → 10배 → 60배(게임 1시간=현실 1초) → 360배 → 1배
    private static readonly float[] DebugSpeedSteps = { 1f, 10f, 60f, 360f };
    private int debugSpeedIndex = 0;
    private float DebugSpeed => DebugSpeedSteps[debugSpeedIndex];
#endif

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
        timer = 0f;
        OnMinuteChanged?.Invoke(); // 새 게임으로 리셋했을 때 시계 화면도 바로 갱신
    }

    /// <summary>
    /// 저장된 시각으로 되돌린다 (불러오기용). 범위를 벗어난 값은 바로잡고, 시계 화면이 바로 갱신되도록 분 이벤트를 알린다.
    /// 시간 이벤트는 알리지 않는다 (작물이 한 시간 더 자란 것으로 처리되면 안 되므로).
    /// </summary>
    public void SetTime(int year, int month, int day, int hour, int minute)
    {
        Year = year;
        Month = Mathf.Clamp(month, 1, 12);
        Day = Mathf.Clamp(day, 1, 31); // 새 게임은 실제 날짜로 시작하므로 31일도 있을 수 있다
        Hour = Mathf.Clamp(hour, 0, 23);
        Minute = Mathf.Clamp(minute, 0, 59);
        timer = 0f;
        OnMinuteChanged?.Invoke();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void OnGUI()
    {
        if (debugSpeedIndex == 0) return;
        GUI.Label(new Rect(10, 10, 300, 24), $"[DEBUG] Time x{DebugSpeed:0}");
    }
#endif

    private void Update()
    {
        float speed = 1f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.F8))
        {
            debugSpeedIndex = (debugSpeedIndex + 1) % DebugSpeedSteps.Length;
            Debug.Log($"[TimeManager] 시간 배속 x{DebugSpeed:0}");
        }
        speed = DebugSpeed;
#endif
        timer += Time.deltaTime * speed;

        // 배속이 높으면 한 프레임에 여러 분이 지날 수 있으므로 while로 처리
        while (timer >= realSecondsPerGameMinute)
        {
            timer -= realSecondsPerGameMinute;
            
            // 시각을 먼저 올바른 값으로 맞춘 뒤에 이벤트를 알린다.
            // (이벤트를 먼저 부르면 구독자가 06:60이나 24시 같은 중간 값을 읽게 된다)
            Minute++;
            elapsedMinutes += 1;
            bool hourChanged = false;

            if (Minute >= 60)
            {
                Minute = 0;
                Hour++;
                hourChanged = true;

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

            OnMinuteChanged?.Invoke();
            if (hourChanged) OnHourChanged?.Invoke();
        }
    }
}
