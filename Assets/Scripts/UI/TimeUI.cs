using UnityEngine;
using TMPro;

[RequireComponent(typeof(TextMeshProUGUI))]
public class TimeUI : MonoBehaviour
{
    [Tooltip("날짜 줄의 글자 크기 (시각 크기 대비 %). 100이면 시각과 같은 크기")]
    [Range(20, 100)] public int dateSizePercent = 100;
    [Tooltip("날짜 줄의 불투명도. 낮추면 시각이 먼저 눈에 들어온다")]
    [Range(0f, 1f)] public float dateOpacity = 1f;

    private TextMeshProUGUI timeText;

    private void Start()
    {
        timeText = GetComponent<TextMeshProUGUI>();
        
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnMinuteChanged += UpdateTimeText;
            UpdateTimeText();
        }

        if (LocalizationManager.Instance != null)
        {
            LocalizationManager.Instance.OnLanguageChanged += UpdateTimeText;
        }
    }

    private void UpdateTimeText()
    {
        if (TimeManager.Instance == null) return;

        int year   = TimeManager.Instance.Year;
        int month  = TimeManager.Instance.Month;
        int day    = TimeManager.Instance.Day;
        int hour   = TimeManager.Instance.Hour;
        int minute = TimeManager.Instance.Minute;

        bool english = LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English;
        // US format: MM/DD/YYYY, Korean format: YYYY년 MM월 DD일
        string date = english ? $"{month:D2}/{day:D2}/{year:D4}" : $"{year:D2}년 {month:D2}월 {day:D2}일";

        // 날짜는 작고 옅게, 시각은 크게
        int alpha = Mathf.RoundToInt(Mathf.Clamp01(dateOpacity) * 255f);
        timeText.text = $"<size={dateSizePercent}%><alpha=#{alpha:X2}>{date}<alpha=#FF></size>\n{hour:D2}:{minute:D2}";
    }

    private void OnDestroy()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnMinuteChanged -= UpdateTimeText;
        }
        
        if (LocalizationManager.Instance != null)
        {
            LocalizationManager.Instance.OnLanguageChanged -= UpdateTimeText;
        }
    }
}
