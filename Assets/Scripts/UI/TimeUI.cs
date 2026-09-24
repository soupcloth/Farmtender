using UnityEngine;
using TMPro;

[RequireComponent(typeof(TextMeshProUGUI))]
public class TimeUI : MonoBehaviour
{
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

        if (LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English)
        {
            // US format: MM/DD/YYYY
            timeText.text = $"{month:D2}/{day:D2}/{year:D4}\n{hour:D2}:{minute:D2}";
        }
        else
        {
            // Korean format
            timeText.text = $"{year:D2}년 {month:D2}월 {day:D2}일\n{hour:D2}:{minute:D2}";
        }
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
