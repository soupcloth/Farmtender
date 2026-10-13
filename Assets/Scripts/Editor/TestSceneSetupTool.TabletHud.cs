using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 화면 오른쪽 위의 태블릿 모양 HUD 생성 코드. 예전의 검은 시계 상자를 대신한다.
// 지금은 시간과 잔고만 보여주고, 나중에 태블릿을 열어 조작하는 화면의 출발점이 된다.
// 모양: 모서리가 둥글고 테두리가 얇은 요즘 태블릿. 상태 줄(신호, 배터리)은 없다.
public static partial class TestSceneSetupTool
{
    // 태블릿 크기 (기준 해상도 1920x1080에서의 픽셀). 16:10 가로 비율.
    private const float TabletHudWidth = 416f;
    private const float TabletHudHeight = 260f;
    private const float TabletHudBezel = 7f;      // 테두리 두께 (얇게)
    private const float TabletHudMargin = 20f;    // 화면 모서리에서 떨어진 거리
    private const float TabletBodyRadius = 28f;   // 몸체 모서리 둥글기
    private const float TabletCardRadius = 14f;   // 화면 안 카드의 모서리 둥글기

    // 둥근 사각형 그림 (모서리만 둥글고 가운데는 늘어나는 9조각 스프라이트)
    private const string RoundedRectSpritePath = SpriteFolder + "/UI_RoundedRect.png";
    private const int RoundedRectRadiusPx = 64;

    private static readonly Color TabletBodyColor = new Color(0.035f, 0.035f, 0.045f, 1f);
    private static readonly Color TabletScreenColor = new Color(0.075f, 0.085f, 0.115f, 0.96f);
    private static readonly Color TabletCardColor = new Color(1f, 1f, 1f, 0.07f);
    private static readonly Color TabletTextColor = new Color(0.96f, 0.97f, 1f, 1f);
    private static readonly Color TabletDimColor = new Color(0.62f, 0.66f, 0.76f, 1f);
    private static readonly Color TabletMoneyColor = new Color(1f, 0.82f, 0.36f, 1f);

    /// <summary>
    /// 오른쪽 위에 태블릿 모양 HUD를 만든다: 얇은 테두리의 둥근 몸체 안 화면에
    /// 날짜와 큰 시각(TimeUI), 그 아래 잔고 카드(MoneyUI)를 놓는다.
    /// </summary>
    private static void BuildTabletHud(Transform canvas, TMP_FontAsset font)
    {
        Sprite rounded = GetOrCreateRoundedRectSprite();

        // 몸체(검정) → 화면. 화면 모서리는 테두리 두께만큼 덜 둥글어야 테두리 굵기가 일정해 보인다
        Image body = CreateTabletImage("Tablet_HUD", canvas, TabletBodyColor);
        RoundTablet(body, rounded, TabletBodyRadius);
        RectTransform bodyRt = body.rectTransform;
        bodyRt.anchorMin = new Vector2(1f, 1f);
        bodyRt.anchorMax = new Vector2(1f, 1f);
        bodyRt.pivot = new Vector2(1f, 1f);
        bodyRt.anchoredPosition = new Vector2(-TabletHudMargin, -TabletHudMargin);
        bodyRt.sizeDelta = new Vector2(TabletHudWidth, TabletHudHeight);

        Image screen = CreateTabletImage("Screen", body.transform, TabletScreenColor);
        RoundTablet(screen, rounded, TabletBodyRadius - TabletHudBezel);
        StretchTablet(screen.rectTransform, TabletHudBezel, TabletHudBezel, TabletHudBezel, TabletHudBezel);

        // ── 잔고 카드 (화면 아래쪽): 왼쪽에 "잔고", 오른쪽에 금액 ──
        const float CardInset = 12f;
        const float CardHeight = 62f;
        const float CardPadding = 18f;
        const float SidePadding = 26f;

        Image moneyCard = CreateTabletImage("Money_Card", screen.transform, TabletCardColor);
        RoundTablet(moneyCard, rounded, TabletCardRadius);
        RectTransform cardRt = moneyCard.rectTransform;
        cardRt.anchorMin = new Vector2(0f, 0f);
        cardRt.anchorMax = new Vector2(1f, 0f);
        cardRt.pivot = new Vector2(0.5f, 0f);
        cardRt.offsetMin = new Vector2(CardInset, CardInset);
        cardRt.offsetMax = new Vector2(-CardInset, CardInset + CardHeight);

        TextMeshProUGUI moneyLabel = CreateTabletText("Money_Label", moneyCard.transform, font, "잔고", 22f, TabletDimColor, TextAlignmentOptions.Left);
        StretchTablet(moneyLabel.rectTransform, CardPadding, 0f, CardPadding, 0f);
        moneyLabel.gameObject.AddComponent<LocalizedText>().textKey = "tablet_balance";

        // 금액: "HOP$ 1,000"처럼 화폐 표기를 숫자 앞에 작게 붙인다 (홍콩달러 HK$와 같은 방식). 글자는 MoneyUI가 만든다.
        TextMeshProUGUI moneyText = CreateTabletText("Money_Text", moneyCard.transform, font, "<size=60%>HOP$</size> 0", 36f, TabletMoneyColor, TextAlignmentOptions.Right);
        moneyText.textWrappingMode = TextWrappingModes.NoWrap;
        StretchTablet(moneyText.rectTransform, CardPadding, 0f, CardPadding, 0f);
        moneyText.gameObject.AddComponent<MoneyUI>();

        // ── 날짜와 시각 (잔고 카드 위, 왼쪽 정렬). TimeUI가 "작은 날짜 줄바꿈 큰 시:분"으로 채운다 ──
        TextMeshProUGUI timeText = CreateTabletText("TimeText", screen.transform, font, string.Empty, 70f, TabletTextColor, TextAlignmentOptions.Left);
        timeText.textWrappingMode = TextWrappingModes.NoWrap;
        timeText.lineSpacing = -18f;
        StretchTablet(timeText.rectTransform, SidePadding, CardInset + CardHeight, SidePadding, 6f);
        TimeUI timeUI = timeText.gameObject.AddComponent<TimeUI>();
        timeUI.dateSizePercent = 33;
        timeUI.dateOpacity = 0.62f;
    }

    // 이미지를 둥근 사각형으로 만든다. radius는 기준 해상도에서의 모서리 반지름(픽셀)
    private static void RoundTablet(Image image, Sprite rounded, float radius)
    {
        if (rounded == null) return; // 그림을 못 만들었으면 각진 사각형으로 둔다

        image.sprite = rounded;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = RoundedRectRadiusPx / Mathf.Max(1f, radius);
    }

    /// <summary>
    /// 모서리가 둥근 흰 사각형 스프라이트를 가져온다 (없으면 만들어 저장한다).
    /// 9조각으로 잘라 쓰므로 어떤 크기로 늘려도 모서리 모양이 유지된다.
    /// </summary>
    private static Sprite GetOrCreateRoundedRectSprite()
    {
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedRectSpritePath);
        if (existing != null) return existing;

        EnsureFolder(SpriteFolder);

        const int r = RoundedRectRadiusPx;
        const int size = r * 2 + 8; // 가운데 늘어나는 부분 8픽셀

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 가장 가까운 모서리 원의 중심까지의 거리로 가장자리를 부드럽게 깎는다
                float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - dist + 0.5f));
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        System.IO.File.WriteAllBytes(RoundedRectSpritePath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(RoundedRectSpritePath, ImportAssetOptions.ForceUpdate);

        TextureImporter importer = AssetImporter.GetAtPath(RoundedRectSpritePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f; // 캔버스 기준값과 같게 (모서리 반지름 계산이 단순해진다)
            importer.spriteBorder = new Vector4(r, r, r, r);
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(RoundedRectSpritePath);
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
