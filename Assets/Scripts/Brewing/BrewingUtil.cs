using TMPro;
using UnityEngine;

/// <summary>양조 시스템 공용 도우미 (시간 표시, 오브젝트 위에 뜨는 상태 글자).</summary>
public static class BrewingUtil
{
    /// <summary>현재 언어의 문구를 가져온다. (LocalizationManager가 없으면 키를 그대로 반환)</summary>
    public static string T(string key)
    {
        return LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText(key) : key;
    }

    /// <summary>{0}, {1} 자리표시자가 있는 문구를 현재 언어로 채운다.</summary>
    public static string F(string key, params object[] args)
    {
        return string.Format(T(key), args);
    }

    /// <summary>아이템 이름을 현재 언어로. 번역이 없으면 에셋의 itemName.</summary>
    public static string ItemName(ItemData item)
    {
        if (item == null) return string.Empty;
        if (LocalizationManager.Instance != null && !string.IsNullOrEmpty(item.itemID))
        {
            string text = LocalizationManager.Instance.GetText(item.itemID);
            if (text != item.itemID) return text;
        }
        return item.itemName;
    }

    /// <summary>
    /// 상태 글자를 다시 만들어야 하는지 판단하는 값. 상태, 화면에 보이는 남은 분, 언어 중 하나라도 바뀌면 값이 달라진다.
    /// 매 프레임 문자열을 만들어 비교하는 대신 이 숫자만 비교한다.
    /// </summary>
    public static int LabelStamp(int state, float minutes)
    {
        // 번역 매니저가 아직 없을 때는 -1로 두어, 나중에 생기면 값이 달라져 글자를 다시 만들게 한다
        int language = LocalizationManager.Instance != null ? (int)LocalizationManager.Instance.currentLanguage : -1;
        int shownSeconds = Mathf.CeilToInt(Mathf.Max(0f, minutes));
        unchecked
        {
            return (state * 31 + language) * 1000003 + shownSeconds;
        }
    }

    /// <summary>
    /// 양조 타이머의 기준 시계: 누적 게임 시간(분). 시간 배속과 함께 빨라진다.
    /// (TimeManager가 없는 테스트 환경에서는 현실 1초를 게임 1분으로 친다)
    /// </summary>
    public static double NowMinutes =>
        TimeManager.Instance != null ? TimeManager.Instance.ElapsedGameMinutes : Time.timeAsDouble;

    /// <summary>남은 게임 시간(분)을 "시간:분" 형태로 표시한다. 예: 65분 → "1:05", 하루 반 → "36:00".</summary>
    public static string FormatGameMinutes(float minutes)
    {
        int total = Mathf.CeilToInt(Mathf.Max(0f, minutes));
        return $"{total / 60}:{total % 60:00}";
    }

    /// <summary>
    /// 월드 공간(오브젝트 위)에 상태를 보여주는 TextMeshPro를 만든다.
    /// 솥/발효통이 "현재 상태"를 항상 머리 위에 표시하는 용도다.
    /// </summary>
    public static TextMeshPro CreateWorldLabel(Transform parent, Vector3 localPosition, TMP_FontAsset font, float fontSize)
    {
        GameObject labelObj = new GameObject("StatusLabel");
        labelObj.transform.SetParent(parent, false);
        labelObj.transform.localPosition = localPosition;

        TextMeshPro label = labelObj.AddComponent<TextMeshPro>();
        if (font != null) label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.text = string.Empty;
        label.rectTransform.sizeDelta = new Vector2(6f, 1.5f);

        MeshRenderer meshRenderer = labelObj.GetComponent<MeshRenderer>();
        if (meshRenderer != null) meshRenderer.sortingOrder = 30; // 오브젝트 위에 보이도록

        return label;
    }
}
