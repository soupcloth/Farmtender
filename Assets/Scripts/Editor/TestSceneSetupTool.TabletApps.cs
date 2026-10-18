using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 태블릿(패드) 안의 화면들: 앱 아이콘이 놓인 홈 화면과 상점 앱.
// 패드 자체(몸체, 시계, 잔고)는 TestSceneSetupTool.TabletHud.cs가 만든다.
public static partial class TestSceneSetupTool
{
    private static readonly Color TabletStoreColor = new Color(0.98f, 0.62f, 0.20f, 1f); // 상점 아이콘 바탕 (주황)
    private static readonly Color TabletKegColor = new Color(0.55f, 0.33f, 0.18f, 1f);   // 술 관리 아이콘 바탕 (나무색)

    /// <summary>
    /// 패드의 내용 자리(content) 안에 홈 화면과 앱 화면들을 만들고, 홈 화면을 돌려준다.
    /// 홈 화면에는 앱 아이콘이 놓이고, 아이콘을 누르면 그 앱 화면으로 바뀐다 (TabletUI.OpenApp).
    /// </summary>
    private static GameObject BuildTabletApps(RectTransform content, TMP_FontAsset font, Sprite rounded)
    {
        GameObject home = new GameObject("Home", typeof(RectTransform));
        home.transform.SetParent(content, false);
        StretchTablet((RectTransform)home.transform, 0f, 0f, 0f, 0f);

        GameObject store = BuildTabletStoreApp(content, font, rounded);

        // ── 상점 아이콘: 주황 바탕에 흰 쇼핑백 ──
        Image storeTile = CreateTabletAppIcon(home.transform, font, rounded, "Store", "상점", "tablet_app_store", TabletStoreColor, 0, store);

        Image handle = CreateTabletImage("Bag_Handle", storeTile.transform, Color.white);
        RoundTablet(handle, rounded, 13f);
        PlaceTablet(handle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(38f, 40f));
        Image handleHole = CreateTabletImage("Bag_Handle_Hole", storeTile.transform, TabletStoreColor);
        RoundTablet(handleHole, rounded, 8f);
        PlaceTablet(handleHole.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(24f, 32f));
        Image bag = CreateTabletImage("Bag_Body", storeTile.transform, Color.white);
        RoundTablet(bag, rounded, 9f);
        PlaceTablet(bag.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(62f, 50f));

        // ── 술 관리 아이콘: 나무색 바탕에 술통 (둥근 몸통 + 테 두 줄) ──
        GameObject kegs = BuildTabletKegApp(content, font, rounded);
        Image kegTile = CreateTabletAppIcon(home.transform, font, rounded, "Kegs", "술 관리", "tablet_app_kegs", TabletKegColor, 1, kegs);
        Image barrel = CreateTabletImage("Barrel", kegTile.transform, new Color(0.93f, 0.80f, 0.60f));
        RoundTablet(barrel, rounded, 18f);
        PlaceTablet(barrel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 66f));
        foreach (float y in new[] { 16f, -16f })
        {
            Image band = CreateTabletImage("Band", kegTile.transform, TabletKegColor);
            PlaceTablet(band.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(60f, 6f));
        }

        return home;
    }

    /// <summary>
    /// 홈 화면에 앱 아이콘 하나(둥근 바탕 + 아래 이름)를 놓는다. index는 왼쪽 위부터의 순서.
    /// 돌려주는 바탕 이미지 위에 아이콘 그림을 그리면 된다.
    /// </summary>
    private static Image CreateTabletAppIcon(Transform home, TMP_FontAsset font, Sprite rounded, string name, string label, string labelKey, Color color, int index, GameObject app)
    {
        const float TileSize = 112f;
        const float CellWidth = 176f;
        const float CellHeight = 164f;
        const int Columns = 6;

        // 버튼 영역 (바탕 + 이름 전체). 투명한 이미지가 클릭을 받는다
        Image cell = CreateTabletImage("App_" + name, home, new Color(1f, 1f, 1f, 0f));
        cell.raycastTarget = true;
        PlaceTablet(cell.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(40f + (index % Columns) * CellWidth, -32f - (index / Columns) * CellHeight), new Vector2(CellWidth - 24f, CellHeight - 12f));

        Image tile = CreateTabletImage("Tile", cell.transform, color);
        RoundTablet(tile, rounded, 28f);
        PlaceTablet(tile.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(TileSize, TileSize));

        TextMeshProUGUI text = CreateTabletText("Label", cell.transform, font, label, 24f, TabletTextColor, TextAlignmentOptions.Center);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform textRt = text.rectTransform;
        textRt.anchorMin = new Vector2(0f, 0f);
        textRt.anchorMax = new Vector2(1f, 0f);
        textRt.pivot = new Vector2(0.5f, 0f);
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = new Vector2(0f, 34f);
        text.gameObject.AddComponent<LocalizedText>().textKey = labelKey;

        AddTabletButton(cell.gameObject, tile);
        TabletAppIcon icon = cell.gameObject.AddComponent<TabletAppIcon>();
        SerializedObject so = new SerializedObject(icon);
        so.FindProperty("app").objectReferenceValue = app;
        so.ApplyModifiedProperties();

        return tile;
    }

    // 태블릿 안에서 쓰는 버튼: 올리면 살짝 밝아지고 누르면 어두워진다. 키보드로는 눌리지 않는다
    private static Button AddTabletButton(GameObject target, Graphic graphic)
    {
        Button button = target.AddComponent<Button>();
        button.targetGraphic = graphic;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color(0.90f, 0.92f, 1f, 1f);
        colors.pressedColor = new Color(0.70f, 0.74f, 0.84f, 1f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        return button;
    }

    /// <summary>
    /// 술 관리 앱 화면을 만든다 (처음에는 꺼 둔다): 위쪽 줄에 홈 버튼과 앱 이름, 그 아래 왼쪽에 "숙성 완료(지하)", 오른쪽에 "바 선반" 목록,
    /// 맨 아래에 안내 문구. 목록의 줄은 TabletKegApp이 상태에 맞춰 그린다 (숙성된 통 올리기, 선반의 통 내리기만 한다).
    /// </summary>
    private static GameObject BuildTabletKegApp(RectTransform content, TMP_FontAsset font, Sprite rounded)
    {
        const float Padding = 28f;
        const float BarHeight = 56f;
        const float HeaderHeight = 44f;
        const float StatusHeight = 40f;

        GameObject app = new GameObject("App_Kegs", typeof(RectTransform));
        app.transform.SetParent(content, false);
        StretchTablet((RectTransform)app.transform, 0f, 0f, 0f, 0f);

        // ── 위쪽 줄: 홈 버튼과 앱 이름 ──
        GameObject bar = new GameObject("Top_Bar", typeof(RectTransform));
        bar.transform.SetParent(app.transform, false);
        RectTransform barRt = (RectTransform)bar.transform;
        barRt.anchorMin = new Vector2(0f, 1f);
        barRt.anchorMax = new Vector2(1f, 1f);
        barRt.pivot = new Vector2(0.5f, 1f);
        barRt.offsetMin = new Vector2(Padding, -Padding - BarHeight);
        barRt.offsetMax = new Vector2(-Padding, -Padding);

        Image back = CreateTabletImage("Back_Button", bar.transform, TabletCardColor);
        back.raycastTarget = true;
        RoundTablet(back, rounded, 16f);
        PlaceTablet(back.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(120f, BarHeight));
        TextMeshProUGUI backText = CreateTabletText("Text", back.transform, font, "< 홈", 24f, TabletTextColor, TextAlignmentOptions.Center);
        StretchTablet(backText.rectTransform, 0f, 0f, 0f, 0f);
        backText.gameObject.AddComponent<LocalizedText>().textKey = "tablet_home";
        Button backButton = AddTabletButton(back.gameObject, back);

        TextMeshProUGUI title = CreateTabletText("Title", bar.transform, font, "술 관리", 34f, TabletTextColor, TextAlignmentOptions.Left);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        StretchTablet(title.rectTransform, 144f, 0f, 0f, 0f);
        title.gameObject.AddComponent<LocalizedText>().textKey = "tablet_app_kegs";

        // ── 두 칸: 왼쪽 숙성 완료, 오른쪽 바 선반 ──
        RectTransform MakeColumn(string name, float xMin, float xMax, string header, string headerKey)
        {
            GameObject column = new GameObject(name, typeof(RectTransform));
            column.transform.SetParent(app.transform, false);
            RectTransform rt = (RectTransform)column.transform;
            rt.anchorMin = new Vector2(xMin, 0f);
            rt.anchorMax = new Vector2(xMax, 1f);
            rt.offsetMin = new Vector2(Padding, Padding + StatusHeight + 12f);
            rt.offsetMax = new Vector2(-Padding * 0.5f, -(Padding + BarHeight + 20f));

            TextMeshProUGUI head = CreateTabletText("Header", column.transform, font, header, 26f, TabletDimColor, TextAlignmentOptions.Left);
            head.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform hrt = head.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.offsetMin = new Vector2(4f, -HeaderHeight);
            hrt.offsetMax = Vector2.zero;
            head.gameObject.AddComponent<LocalizedText>().textKey = headerKey;

            GameObject list = new GameObject("List", typeof(RectTransform));
            list.transform.SetParent(column.transform, false);
            RectTransform lrt = (RectTransform)list.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = new Vector2(0f, -HeaderHeight - 8f);
            return lrt;
        }
        RectTransform readyList = MakeColumn("Ready_Column", 0f, 0.5f, "숙성 완료 (지하)", "kegs_section_ready");
        RectTransform shelfList = MakeColumn("Shelf_Column", 0.5f, 1f, "바 선반", "kegs_section_shelf");

        // ── 맨 아래 안내 ──
        TextMeshProUGUI status = CreateTabletText("Status", app.transform, font, "", 22f, TabletDimColor, TextAlignmentOptions.Left);
        status.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform srt = status.rectTransform;
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(1f, 0f);
        srt.pivot = new Vector2(0.5f, 0f);
        srt.offsetMin = new Vector2(Padding + 4f, Padding);
        srt.offsetMax = new Vector2(-Padding, Padding + StatusHeight);

        TabletKegApp kegApp = app.AddComponent<TabletKegApp>();
        SerializedObject so = new SerializedObject(kegApp);
        so.FindProperty("backButton").objectReferenceValue = backButton;
        so.FindProperty("readyList").objectReferenceValue = readyList;
        so.FindProperty("shelfList").objectReferenceValue = shelfList;
        so.FindProperty("statusText").objectReferenceValue = status;
        so.FindProperty("font").objectReferenceValue = font;
        so.FindProperty("rounded").objectReferenceValue = rounded;
        so.FindProperty("cardColor").colorValue = TabletCardColor;
        so.FindProperty("textColor").colorValue = TabletTextColor;
        so.FindProperty("dimColor").colorValue = TabletDimColor;
        so.ApplyModifiedProperties();

        app.SetActive(false);
        return app;
    }

    /// <summary>
    /// 상점 앱 화면을 만든다 (처음에는 꺼 둔다): 위쪽 줄에 홈 버튼, 앱 이름, 신품/중고 탭이 있고
    /// 그 아래에 탭마다의 화면(Page_New, Page_Used)이 있다. 상품 목록은 앞으로 각 화면 아래에 만든다.
    /// </summary>
    private static GameObject BuildTabletStoreApp(RectTransform content, TMP_FontAsset font, Sprite rounded)
    {
        const float Padding = 28f;
        const float BarHeight = 56f;

        GameObject app = new GameObject("App_Store", typeof(RectTransform));
        app.transform.SetParent(content, false);
        StretchTablet((RectTransform)app.transform, 0f, 0f, 0f, 0f);

        // ── 위쪽 줄 ──
        GameObject bar = new GameObject("Top_Bar", typeof(RectTransform));
        bar.transform.SetParent(app.transform, false);
        RectTransform barRt = (RectTransform)bar.transform;
        barRt.anchorMin = new Vector2(0f, 1f);
        barRt.anchorMax = new Vector2(1f, 1f);
        barRt.pivot = new Vector2(0.5f, 1f);
        barRt.offsetMin = new Vector2(Padding, -Padding - BarHeight);
        barRt.offsetMax = new Vector2(-Padding, -Padding);

        // 홈 버튼 (왼쪽)
        Image back = CreateTabletImage("Back_Button", bar.transform, TabletCardColor);
        back.raycastTarget = true;
        RoundTablet(back, rounded, 16f);
        PlaceTablet(back.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(120f, BarHeight));
        TextMeshProUGUI backText = CreateTabletText("Text", back.transform, font, "< 홈", 24f, TabletTextColor, TextAlignmentOptions.Center);
        StretchTablet(backText.rectTransform, 0f, 0f, 0f, 0f);
        backText.gameObject.AddComponent<LocalizedText>().textKey = "tablet_home";
        Button backButton = AddTabletButton(back.gameObject, back);

        // 앱 이름 (홈 버튼 오른쪽)
        TextMeshProUGUI title = CreateTabletText("Title", bar.transform, font, "상점", 34f, TabletTextColor, TextAlignmentOptions.Left);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        StretchTablet(title.rectTransform, 144f, 0f, 0f, 0f);
        title.gameObject.AddComponent<LocalizedText>().textKey = "tablet_app_store";

        // 탭 (가운데): 둥근 바탕 안에 신품 / 중고가 나란히 있고, 고른 쪽만 밝게 칠한다
        const float TabWidth = 190f;
        const float TabGap = 6f;
        Image tabs = CreateTabletImage("Tabs", bar.transform, TabletCardColor);
        RoundTablet(tabs, rounded, 18f);
        PlaceTablet(tabs.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(TabWidth * 2f + TabGap * 3f, BarHeight));

        string[] tabNames = { "New", "Used" };
        string[] tabTexts = { "신품", "중고" };
        string[] tabKeys = { "store_tab_new", "store_tab_used" };
        string[] emptyTexts = { "아직 판매 중인 신품이 없습니다.", "아직 판매 중인 중고품이 없습니다." };
        string[] emptyKeys = { "store_empty_new", "store_empty_used" };

        TabletStoreApp storeApp = app.AddComponent<TabletStoreApp>();
        SerializedObject so = new SerializedObject(storeApp);
        so.FindProperty("backButton").objectReferenceValue = backButton;
        SerializedProperty buttonsProp = so.FindProperty("tabButtons");
        SerializedProperty backgroundsProp = so.FindProperty("tabBackgrounds");
        SerializedProperty labelsProp = so.FindProperty("tabLabels");
        SerializedProperty pagesProp = so.FindProperty("pages");
        buttonsProp.arraySize = backgroundsProp.arraySize = labelsProp.arraySize = pagesProp.arraySize = tabNames.Length;

        for (int i = 0; i < tabNames.Length; i++)
        {
            Image tab = CreateTabletImage("Tab_" + tabNames[i], tabs.transform, new Color(1f, 1f, 1f, 0f));
            tab.raycastTarget = true;
            RoundTablet(tab, rounded, 13f);
            PlaceTablet(tab.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(TabGap + i * (TabWidth + TabGap), 0f), new Vector2(TabWidth, BarHeight - TabGap * 2f));
            TextMeshProUGUI tabText = CreateTabletText("Text", tab.transform, font, tabTexts[i], 26f, TabletDimColor, TextAlignmentOptions.Center);
            StretchTablet(tabText.rectTransform, 0f, 0f, 0f, 0f);
            tabText.gameObject.AddComponent<LocalizedText>().textKey = tabKeys[i];
            Button tabButton = AddTabletButton(tab.gameObject, tab);

            // 이 탭의 화면: 지금은 비어 있다는 안내만 있다
            GameObject page = new GameObject("Page_" + tabNames[i], typeof(RectTransform));
            page.transform.SetParent(app.transform, false);
            StretchTablet((RectTransform)page.transform, Padding, Padding, Padding, Padding + BarHeight + 20f);
            TextMeshProUGUI empty = CreateTabletText("Empty_Text", page.transform, font, emptyTexts[i], 26f, TabletDimColor, TextAlignmentOptions.Center);
            StretchTablet(empty.rectTransform, 0f, 0f, 0f, 0f);
            empty.gameObject.AddComponent<LocalizedText>().textKey = emptyKeys[i];
            page.SetActive(i == 0);

            buttonsProp.GetArrayElementAtIndex(i).objectReferenceValue = tabButton;
            backgroundsProp.GetArrayElementAtIndex(i).objectReferenceValue = tab;
            labelsProp.GetArrayElementAtIndex(i).objectReferenceValue = tabText;
            pagesProp.GetArrayElementAtIndex(i).objectReferenceValue = page;
        }
        so.ApplyModifiedProperties();

        app.SetActive(false);
        return app;
    }
}
