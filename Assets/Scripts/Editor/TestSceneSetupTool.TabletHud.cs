using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 화면 오른쪽 위의 태블릿 모양 HUD 생성 코드. 예전의 검은 시계 상자를 대신한다.
// 지금은 시간과 잔고만 보여주고, 나중에 태블릿을 열어 조작하는 화면의 출발점이 된다.
public static partial class TestSceneSetupTool
{
    // 태블릿 크기 (기준 해상도 1920x1080에서의 픽셀). 16:10 가로 비율.
    private const float TabletHudWidth = 416f;
    private const float TabletHudHeight = 260f;
    private const float TabletHudBezel = 14f;    // 테두리 두께
    private const float TabletHudMargin = 20f;   // 화면 모서리에서 떨어진 거리

    private static readonly Color TabletBezelColor = new Color(0.10f, 0.10f, 0.12f, 1f);
    private static readonly Color TabletRimColor = new Color(0.30f, 0.31f, 0.35f, 1f);
    private static readonly Color TabletScreenColor = new Color(0.07f, 0.09f, 0.15f, 0.97f);
    private static readonly Color TabletBarColor = new Color(0.12f, 0.15f, 0.24f, 1f);
    private static readonly Color TabletTextColor = new Color(0.93f, 0.95f, 1f, 1f);
    private static readonly Color TabletDimColor = new Color(0.60f, 0.66f, 0.80f, 1f);
    private static readonly Color TabletMoneyColor = new Color(1f, 0.82f, 0.36f, 1f);

    /// <summary>
    /// 오른쪽 위에 태블릿 모양 HUD를 만든다: 테두리(카메라 점 포함) 안의 화면에
    /// 위쪽 상태 줄, 날짜와 시각(TimeUI), 잔고(MoneyUI)를 놓는다.
    /// </summary>
    private static void BuildTabletHud(Transform canvas, TMP_FontAsset font)
    {
        // 바깥 테두리(밝은 금속 테) → 안쪽 테두리(검정) → 화면
        Image rim = CreateTabletImage("Tablet_HUD", canvas, TabletRimColor);
        RectTransform rimRt = rim.rectTransform;
        rimRt.anchorMin = new Vector2(1f, 1f);
        rimRt.anchorMax = new Vector2(1f, 1f);
        rimRt.pivot = new Vector2(1f, 1f);
        rimRt.anchoredPosition = new Vector2(-TabletHudMargin, -TabletHudMargin);
        rimRt.sizeDelta = new Vector2(TabletHudWidth, TabletHudHeight);

        Image bezel = CreateTabletImage("Bezel", rim.transform, TabletBezelColor);
        StretchTablet(bezel.rectTransform, 3f, 3f, 3f, 3f);

        Image screen = CreateTabletImage("Screen", bezel.transform, TabletScreenColor);
        StretchTablet(screen.rectTransform, TabletHudBezel, TabletHudBezel, TabletHudBezel, TabletHudBezel);

        // 카메라 점 (가로로 든 태블릿의 왼쪽 테두리 한가운데)
        Image cameraDot = CreateTabletImage("Camera", bezel.transform, TabletRimColor);
        PlaceTablet(cameraDot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(TabletHudBezel * 0.5f, 0f), new Vector2(5f, 5f));

        // ── 위쪽 상태 줄: 왼쪽에 신호 막대, 오른쪽에 배터리 ──
        const float BarHeight = 24f;
        Image statusBar = CreateTabletImage("Status_Bar", screen.transform, TabletBarColor);
        RectTransform barRt = statusBar.rectTransform;
        barRt.anchorMin = new Vector2(0f, 1f);
        barRt.anchorMax = new Vector2(1f, 1f);
        barRt.pivot = new Vector2(0.5f, 1f);
        barRt.anchoredPosition = Vector2.zero;
        barRt.sizeDelta = new Vector2(0f, BarHeight);

        for (int i = 0; i < 4; i++)
        {
            Image signal = CreateTabletImage("Signal", statusBar.transform, TabletDimColor);
            float h = 5f + 3f * i;
            PlaceTablet(signal.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f + 6f * i, 6f), new Vector2(4f, h));
        }

        Image batteryFrame = CreateTabletImage("Battery_Frame", statusBar.transform, TabletDimColor);
        PlaceTablet(batteryFrame.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(28f, 12f));
        Image batteryInside = CreateTabletImage("Battery_Inside", batteryFrame.transform, TabletBarColor);
        StretchTablet(batteryInside.rectTransform, 2f, 2f, 2f, 2f);
        Image batteryLevel = CreateTabletImage("Battery_Level", batteryInside.transform, new Color(0.45f, 0.85f, 0.50f, 1f));
        batteryLevel.rectTransform.anchorMin = new Vector2(0f, 0f);
        batteryLevel.rectTransform.anchorMax = new Vector2(0.8f, 1f);
        batteryLevel.rectTransform.offsetMin = new Vector2(1f, 1f);
        batteryLevel.rectTransform.offsetMax = new Vector2(-1f, -1f);
        Image batteryTip = CreateTabletImage("Battery_Tip", statusBar.transform, TabletDimColor);
        PlaceTablet(batteryTip.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(3f, 6f));

        // ── 잔고 줄 (화면 아래쪽): 왼쪽에 "잔고", 오른쪽에 금액 ──
        const float MoneyRowHeight = 62f;
        const float SidePadding = 18f;

        Image moneyRow = CreateTabletImage("Money_Row", screen.transform, TabletBarColor);
        RectTransform moneyRt = moneyRow.rectTransform;
        moneyRt.anchorMin = new Vector2(0f, 0f);
        moneyRt.anchorMax = new Vector2(1f, 0f);
        moneyRt.pivot = new Vector2(0.5f, 0f);
        moneyRt.anchoredPosition = Vector2.zero;
        moneyRt.sizeDelta = new Vector2(0f, MoneyRowHeight);

        TextMeshProUGUI moneyLabel = CreateTabletText("Money_Label", moneyRow.transform, font, "잔고", 26f, TabletDimColor, TextAlignmentOptions.Left);
        StretchTablet(moneyLabel.rectTransform, SidePadding, 0f, SidePadding, 0f);
        moneyLabel.gameObject.AddComponent<LocalizedText>().textKey = "tablet_balance";

        // 금액: 화폐 기호(홉) + 숫자를 오른쪽에 붙여 나란히 놓는다. 숫자 자릿수가 바뀌어도 기호가 바로 앞에 붙어 다닌다.
        GameObject amountObj = new GameObject("Money_Amount", typeof(RectTransform));
        amountObj.transform.SetParent(moneyRow.transform, false);
        StretchTablet((RectTransform)amountObj.transform, SidePadding, 0f, SidePadding, 0f);
        HorizontalLayoutGroup amountLayout = amountObj.AddComponent<HorizontalLayoutGroup>();
        amountLayout.childAlignment = TextAnchor.MiddleRight;
        amountLayout.spacing = 8f;
        amountLayout.childControlWidth = true;
        amountLayout.childControlHeight = true;
        amountLayout.childForceExpandWidth = false;
        amountLayout.childForceExpandHeight = false;

        BuildHopSymbol(amountObj.transform, font, 36f, TabletMoneyColor);

        TextMeshProUGUI moneyText = CreateTabletText("Money_Text", amountObj.transform, font, "0", 36f, TabletMoneyColor, TextAlignmentOptions.Right);
        moneyText.textWrappingMode = TextWrappingModes.NoWrap;
        moneyText.gameObject.AddComponent<MoneyUI>();

        // ── 날짜와 시각 (상태 줄과 잔고 줄 사이). TimeUI가 "날짜 줄바꿈 시:분"으로 채운다 ──
        TextMeshProUGUI timeText = CreateTabletText("TimeText", screen.transform, font, string.Empty, 38f, TabletTextColor, TextAlignmentOptions.Center);
        timeText.characterSpacing = 3f;
        timeText.lineSpacing = 6f;
        StretchTablet(timeText.rectTransform, 8f, MoneyRowHeight, 8f, BarHeight);
        timeText.gameObject.AddComponent<TimeUI>();
    }

    /// <summary>
    /// 화폐 기호 "홉": 글자 H에 대각선 줄 하나를 그은 모양 ($처럼 글자에 줄을 그은 기호).
    /// 글꼴에 그런 글자가 없어도 되도록, H 글자 위에 기울인 얇은 막대를 겹쳐서 만든다.
    /// </summary>
    private static void BuildHopSymbol(Transform parent, TMP_FontAsset font, float fontSize, Color color)
    {
        GameObject symbol = new GameObject("Hop_Symbol", typeof(RectTransform));
        symbol.transform.SetParent(parent, false);
        LayoutElement size = symbol.AddComponent<LayoutElement>();
        size.preferredWidth = fontSize * 0.78f;
        size.preferredHeight = fontSize * 1.2f;

        TextMeshProUGUI letter = CreateTabletText("H", symbol.transform, font, "H", fontSize, color, TextAlignmentOptions.Center);
        StretchTablet(letter.rectTransform, 0f, 0f, 0f, 0f);

        // 대각선 줄: 왼쪽 아래에서 오른쪽 위로. 글자보다 조금 길게 삐져나오게 해서 잘 보이게 한다.
        Image slash = CreateTabletImage("Slash", symbol.transform, color);
        RectTransform slashRt = slash.rectTransform;
        slashRt.anchorMin = new Vector2(0.5f, 0.5f);
        slashRt.anchorMax = new Vector2(0.5f, 0.5f);
        slashRt.pivot = new Vector2(0.5f, 0.5f);
        slashRt.anchoredPosition = Vector2.zero;
        slashRt.sizeDelta = new Vector2(fontSize * 1.15f, Mathf.Max(3f, fontSize * 0.09f));
        slashRt.localRotation = Quaternion.Euler(0f, 0f, 52f);
    }

    private static Image CreateTabletImage(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        Image image = obj.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false; // HUD는 클릭을 가로채지 않는다
        return image;
    }

    private static TextMeshProUGUI CreateTabletText(string name, Transform parent, TMP_FontAsset font, string text, float size, Color color, TextAlignmentOptions alignment)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        return tmp;
    }

    // 부모를 꽉 채우되 네 변에서 주어진 만큼 안쪽으로 들인다
    private static void StretchTablet(RectTransform rect, float left, float bottom, float right, float top)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void PlaceTablet(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
