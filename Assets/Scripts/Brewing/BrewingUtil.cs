using TMPro;
using UnityEngine;

/// <summary>양조 시스템 공용 도우미 (시간 표시, 오브젝트 위에 뜨는 상태 글자).</summary>
public static class BrewingUtil
{
    /// <summary>남은 시간을 "1:05" 같은 형태로 표시한다.</summary>
    public static string FormatSeconds(float seconds)
    {
        int total = Mathf.CeilToInt(Mathf.Max(0f, seconds));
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
