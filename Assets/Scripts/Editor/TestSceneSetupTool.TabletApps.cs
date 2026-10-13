using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 태블릿(패드) 안의 화면들: 앱 아이콘이 놓인 홈 화면과 상점 앱.
// 패드 자체(몸체, 시계, 잔고)는 TestSceneSetupTool.TabletHud.cs가 만든다.
public static partial class TestSceneSetupTool
{
    private static readonly Color TabletStoreColor = new Color(0.98f, 0.62f, 0.20f, 1f); // 상점 아이콘 바탕 (주황)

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
