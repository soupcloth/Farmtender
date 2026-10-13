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

        // ── 클릭하면 패드가 열린다. 오른쪽 위에 단축키(R)를 작게 적어 둔다 ──
        body.raycastTarget = true;
        Button hudButton = body.gameObject.AddComponent<Button>();
        hudButton.targetGraphic = screen;
        ColorBlock hudColors = hudButton.colors;
        hudColors.highlightedColor = new Color(0.86f, 0.90f, 1f, 1f);
        hudColors.pressedColor = new Color(0.70f, 0.74f, 0.84f, 1f);
        hudColors.selectedColor = Color.white;
        hudColors.fadeDuration = 0.08f;
        hudButton.colors = hudColors;
        Navigation hudNavigation = hudButton.navigation;
        hudNavigation.mode = Navigation.Mode.None; // 키보드(WASD/스페이스)로 눌리지 않게
        hudButton.navigation = hudNavigation;

        Image keyCap = CreateTabletImage("Key_Hint", screen.transform, TabletCardColor);
        RoundTablet(keyCap, rounded, 9f);
        PlaceTablet(keyCap.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-CardInset, -CardInset), new Vector2(34f, 34f));
        TextMeshProUGUI keyText = CreateTabletText("Key_Text", keyCap.transform, font, "R", 20f, TabletDimColor, TextAlignmentOptions.Center);
        StretchTablet(keyText.rectTransform, 0f, 0f, 0f, 0f);

        BuildTabletPad(canvas, font, rounded, hudButton);
    }

    // ── 패드 (태블릿 HUD를 클릭하거나 R을 누르면 화면 가운데에 크게 열린다) ──
    // 오른쪽 위의 태블릿이 그대로 커진 것처럼 보이도록, 테두리와 모서리를 HUD와 같은 비율로 키운다
    private const float TabletPadWidth = 1280f;   // 16:10
    private const float TabletPadHeight = 800f;
    private const float TabletPadZoom = TabletPadWidth / TabletHudWidth;
    private const float TabletPadBezel = TabletHudBezel * TabletPadZoom;
    private const float TabletPadRadius = TabletBodyRadius * TabletPadZoom;
    private const float TabletPadHeaderHeight = 150f;

    /// <summary>
    /// 패드 화면을 만든다: 화면 전체를 덮는 어두운 배경 위에 큰 태블릿을 놓고,
    /// 그 화면 위쪽에 날짜·시각과 잔고를, 아래에는 앞으로 내용이 들어갈 빈 자리(Content)를 둔다.
    /// 열고 닫는 일은 TabletUI가 맡는다: 오른쪽 위 HUD 자리에서 가운데로 커지며 나타난다.
    /// </summary>
    private static void BuildTabletPad(Transform canvas, TMP_FontAsset font, Sprite rounded, Button hudButton)
    {
        GameObject panel = new GameObject("Tablet_Pad_Panel", typeof(RectTransform));
        panel.transform.SetParent(canvas, false);
        StretchTablet((RectTransform)panel.transform, 0f, 0f, 0f, 0f);
        CanvasGroup panelGroup = panel.AddComponent<CanvasGroup>();

        // 어두운 배경: 클릭하면 닫힌다. 패드와 형제로 두어야 패드를 클릭했을 때는 닫히지 않는다
        Image backdrop = CreateTabletImage("Backdrop", panel.transform, new Color(0f, 0f, 0f, 0.5f));
        backdrop.raycastTarget = true;
        StretchTablet(backdrop.rectTransform, 0f, 0f, 0f, 0f);
        Button backdropButton = backdrop.gameObject.AddComponent<Button>();
        backdropButton.transition = Selectable.Transition.None;

        Image body = CreateTabletImage("Pad", panel.transform, TabletBodyColor);
        body.raycastTarget = true; // 패드 위 클릭이 뒤의 배경이나 게임 화면으로 새지 않게 막는다
        RoundTablet(body, rounded, TabletPadRadius);
        PlaceTablet(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(TabletPadWidth, TabletPadHeight));

        Image screen = CreateTabletImage("Screen", body.transform, new Color(TabletScreenColor.r, TabletScreenColor.g, TabletScreenColor.b, 1f));
        RoundTablet(screen, rounded, TabletPadRadius - TabletPadBezel);
        StretchTablet(screen.rectTransform, TabletPadBezel, TabletPadBezel, TabletPadBezel, TabletPadBezel);

        // 화면 내용 묶음: 패드가 커지는 동안 서서히 나타난다 (화면 바탕은 처음부터 보여야 하므로 따로 묶는다)
        GameObject inner = new GameObject("Screen_Content", typeof(RectTransform));
        inner.transform.SetParent(screen.transform, false);
        StretchTablet((RectTransform)inner.transform, 0f, 0f, 0f, 0f);
        CanvasGroup contentGroup = inner.AddComponent<CanvasGroup>();

        // ── 위쪽: 왼쪽에 날짜와 시각, 오른쪽에 잔고 카드 ──
        const float Side = 56f;

        GameObject header = new GameObject("Header", typeof(RectTransform));
        header.transform.SetParent(inner.transform, false);
        RectTransform headerRt = (RectTransform)header.transform;
        headerRt.anchorMin = new Vector2(0f, 1f);
        headerRt.anchorMax = new Vector2(1f, 1f);
        headerRt.pivot = new Vector2(0.5f, 1f);
        headerRt.offsetMin = new Vector2(Side, -TabletPadHeaderHeight - 24f);
        headerRt.offsetMax = new Vector2(-Side, -24f);

        TextMeshProUGUI timeText = CreateTabletText("TimeText", header.transform, font, string.Empty, 92f, TabletTextColor, TextAlignmentOptions.Left);
        timeText.textWrappingMode = TextWrappingModes.NoWrap;
        timeText.lineSpacing = -18f;
        StretchTablet(timeText.rectTransform, 0f, 0f, 0f, 0f);
        TimeUI timeUI = timeText.gameObject.AddComponent<TimeUI>();
        timeUI.dateSizePercent = 32;
        timeUI.dateOpacity = 0.62f;

        Image moneyCard = CreateTabletImage("Money_Card", header.transform, TabletCardColor);
        RoundTablet(moneyCard, rounded, 22f);
        PlaceTablet(moneyCard.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(430f, 96f));

        TextMeshProUGUI moneyLabel = CreateTabletText("Money_Label", moneyCard.transform, font, "잔고", 28f, TabletDimColor, TextAlignmentOptions.Left);
        StretchTablet(moneyLabel.rectTransform, 26f, 0f, 26f, 0f);
        moneyLabel.gameObject.AddComponent<LocalizedText>().textKey = "tablet_balance";

        TextMeshProUGUI moneyText = CreateTabletText("Money_Text", moneyCard.transform, font, "<size=60%>HOP$</size> 0", 48f, TabletMoneyColor, TextAlignmentOptions.Right);
        moneyText.textWrappingMode = TextWrappingModes.NoWrap;
        StretchTablet(moneyText.rectTransform, 26f, 0f, 26f, 0f);
        moneyText.gameObject.AddComponent<MoneyUI>();

        // ── 내용 자리: 앞으로 만들 화면들이 여기에 들어간다 (TabletUI.ContentRoot) ──
        const float FooterHeight = 56f;
        Image content = CreateTabletImage("Content", inner.transform, new Color(1f, 1f, 1f, 0.035f));
        RoundTablet(content, rounded, 26f);
        StretchTablet(content.rectTransform, Side - 16f, FooterHeight, Side - 16f, TabletPadHeaderHeight + 40f);

        // ── 아래쪽: 닫는 방법 안내 ──
        TextMeshProUGUI closeHint = CreateTabletText("Close_Hint", inner.transform, font, "R : 닫기   ESC : 뒤로", 22f, TabletDimColor, TextAlignmentOptions.Center);
        RectTransform hintRt = closeHint.rectTransform;
        hintRt.anchorMin = new Vector2(0f, 0f);
        hintRt.anchorMax = new Vector2(1f, 0f);
        hintRt.pivot = new Vector2(0.5f, 0f);
        hintRt.offsetMin = new Vector2(0f, 0f);
        hintRt.offsetMax = new Vector2(0f, FooterHeight);
        closeHint.gameObject.AddComponent<LocalizedText>().textKey = "tablet_close_hint";

        // 열고 닫는 스크립트는 늘 켜져 있는 HUD 쪽에 붙인다 (패드는 닫혀 있을 때 꺼지므로)
        TabletUI tabletUI = hudButton.gameObject.AddComponent<TabletUI>();
        SerializedObject so = new SerializedObject(tabletUI);
        so.FindProperty("panel").objectReferenceValue = panel;
        so.FindProperty("pad").objectReferenceValue = body.rectTransform;
        so.FindProperty("contentRoot").objectReferenceValue = content.rectTransform;
        so.FindProperty("homeScreen").objectReferenceValue = BuildTabletApps(content.rectTransform, font, rounded); // 홈 화면과 앱들 (TestSceneSetupTool.TabletApps.cs)
        so.FindProperty("panelGroup").objectReferenceValue = panelGroup;
        so.FindProperty("contentGroup").objectReferenceValue = contentGroup;
        so.FindProperty("hudRect").objectReferenceValue = hudButton.transform as RectTransform;
        so.FindProperty("hudGroup").objectReferenceValue = hudButton.gameObject.AddComponent<CanvasGroup>(); // 패드가 나와 있는 동안 HUD를 숨기는 데 쓴다
        so.FindProperty("hudButton").objectReferenceValue = hudButton;
        so.FindProperty("backdropButton").objectReferenceValue = backdropButton;
        so.ApplyModifiedProperties();

        panel.SetActive(false);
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
