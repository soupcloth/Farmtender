using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 지하 양조장(Brewery_Basement) 전용 생성 코드. 양조장 작업이 TestSceneSetupTool.cs와 겹쳐
// 충돌하지 않도록 partial 클래스의 별도 파일로 분리했다.
public static partial class TestSceneSetupTool
{
    // 바닥은 24x16 (x -12~12, y -8~8). 위/아래 벽 안쪽 끝이 y = ±8.
    private const float BreweryHalfWidth = 12f;
    private const float BreweryHalfHeight = 8f;

    private const float TankWidth = 2f;    // 가로 한 칸. 24 / 2 = 12칸이 정확히 벽에서 벽까지 채운다
    private const float TankDepth = 2.5f;  // 벽에서 방 안쪽으로 나오는 길이
    private const float TankGap = 0.1f;    // 옆 탱크와 보이게 하는 틈 (충돌/배치 칸은 TankWidth 그대로)

    private const string ItemsFolder = "Assets/Resources/Items";
    private const string RecipesFolder = "Assets/Resources/Recipes";

    /// <summary>
    /// 양조장 전체를 만든다: 벽을 따라 놓인 발효통, 중앙의 끓임 솥 3개, 이송 기계, 양조 UI 매니저.
    /// 재료/레시피 에셋도 없으면 만든다(있으면 건드리지 않음).
    /// </summary>
    private static void BuildBrewery(Transform breweryRoot, Vector2 stairsLocalCenter, Vector2 stairsSize)
    {
        EnsureBrewingAssets();
        TMPro.TMP_FontAsset font = LoadFont();

        List<FermentationTank> tanks = BuildBreweryTanks(breweryRoot, stairsLocalCenter, stairsSize, font);
        List<BoilKettle> kettles = BuildBoilKettles(breweryRoot, font);
        BuildTransferMachine(breweryRoot, kettles, tanks, font);

        GameObject uiManager = new GameObject("BrewingUIManager");
        uiManager.transform.SetParent(breweryRoot, false);
        uiManager.AddComponent<BrewingUIManager>().SetFont(font);
    }

    // ═══════════════════════════════════════════════════════════
    //  발효통 (벽을 따라 벽에서 벽까지)
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// 발효통을 양조장 위쪽 벽과 아래쪽 벽을 따라 벽에서 벽까지 가득 채운다.
    /// 계단(Stairs_To_Pub)이 있는 칸만 비워 둔다.
    /// </summary>
    private static List<FermentationTank> BuildBreweryTanks(Transform breweryRoot, Vector2 stairsLocalCenter, Vector2 stairsSize, TMPro.TMP_FontAsset font)
    {
        Transform tanksRoot = new GameObject("Brew_Tanks").transform;
        tanksRoot.SetParent(breweryRoot, false);

        List<FermentationTank> result = new List<FermentationTank>();
        int count = Mathf.RoundToInt(BreweryHalfWidth * 2f / TankWidth);
        float rowY = BreweryHalfHeight - TankDepth * 0.5f;

        for (int row = 0; row < 2; row++)
        {
            bool isTopRow = row == 0;
            float y = isTopRow ? rowY : -rowY;
            string prefix = isTopRow ? "T" : "B";

            for (int i = 0; i < count; i++)
            {
                float x = -BreweryHalfWidth + TankWidth * (i + 0.5f);

                // 계단과 겹치는 칸은 비워서 계단이 막히지 않게 한다
                if (OverlapsStairs(x, y, stairsLocalCenter, stairsSize)) continue;

                string id = $"{prefix}{i + 1:00}";
                result.Add(CreateBrewTank(tanksRoot, $"Tank_{id}", $"발효통 {id}", new Vector3(x, y, 0f), isTopRow, font));
            }
        }

        return result;
    }

    private static bool OverlapsStairs(float x, float y, Vector2 stairsCenter, Vector2 stairsSize)
    {
        float halfW = TankWidth * 0.5f + stairsSize.x * 0.5f;
        float halfH = TankDepth * 0.5f + stairsSize.y * 0.5f;
        return Mathf.Abs(x - stairsCenter.x) < halfW && Mathf.Abs(y - stairsCenter.y) < halfH;
    }

    /// <summary>
    /// 구리빛 발효통 하나. 몸통(충돌 + FermentationTank) + 벽 쪽 어두운 띠 + 하이라이트 + 방 쪽 밸브.
    /// 현재 상태는 방 쪽(통로 쪽) 바닥에 글자로 항상 표시한다.
    /// </summary>
    private static FermentationTank CreateBrewTank(Transform parent, string objectName, string displayName, Vector3 localPos, bool isTopRow, TMPro.TMP_FontAsset font)
    {
        // 방 안쪽을 향하는 방향: 위쪽 줄은 아래(-1), 아래쪽 줄은 위(+1)
        float toRoom = isTopRow ? -1f : 1f;

        GameObject body = CreateQuadSprite(objectName);
        body.transform.SetParent(parent, false);
        body.transform.localPosition = localPos;
        body.transform.localScale = new Vector3(TankWidth - TankGap, TankDepth, 1f);
        body.layer = LayerMask.NameToLayer("Interactable");
        SpriteRenderer bodySr = body.GetComponent<SpriteRenderer>();
        bodySr.color = new Color(0.72f, 0.45f, 0.22f); // 구리색
        bodySr.sortingOrder = 1;

        BoxCollider2D col = body.AddComponent<BoxCollider2D>();
        col.size = Vector2.one; // 스케일에 맞춰 자동 계산됨

        // 벽에 붙은 쪽의 어두운 띠
        AddTankPart(body.transform, "Back_Band", new Vector2(0f, -toRoom * 0.4f), new Vector2(1f, 0.2f),
            new Color(0.5f, 0.3f, 0.14f), isCircle: false);

        // 세로 하이라이트
        AddTankPart(body.transform, "Highlight", new Vector2(-0.3f, 0f), new Vector2(0.12f, 0.7f),
            new Color(0.93f, 0.7f, 0.45f), isCircle: false);

        // 방 쪽 밸브
        AddTankPart(body.transform, "Valve", new Vector2(0f, toRoom * 0.35f), new Vector2(0.21f, 0.16f), // 몸통 스케일(1.9 x 2.5)을 보정해 실제로는 약 0.4 x 0.4의 원
            new Color(0.2f, 0.2f, 0.22f), isCircle: true);

        FermentationTank tank = body.AddComponent<FermentationTank>();
        tank.tankName = displayName;

        // 상태 글자는 스케일이 1인 부모(parent) 아래에 둬서 글자가 찌그러지지 않게 한다
        Vector3 labelPos = localPos + new Vector3(0f, toRoom * (TankDepth * 0.5f + 0.55f), 0f);
        tank.SetStatusLabel(BrewingUtil.CreateWorldLabel(parent, labelPos, font, 3f));

        return tank;
    }

    // 몸통 로컬 좌표(몸통 크기 = 1x1 기준 비율)로 배치하는 장식 조각
    private static void AddTankPart(Transform body, string name, Vector2 localPos, Vector2 localScale, Color color, bool isCircle)
    {
        GameObject part = isCircle ? CreateCircleSprite(name) : CreateQuadSprite(name);
        part.transform.SetParent(body, false);
        part.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        part.transform.localScale = new Vector3(localScale.x, localScale.y, 1f);

        SpriteRenderer sr = part.GetComponent<SpriteRenderer>();
        sr.color = color;
        sr.sortingOrder = 2;
    }

    // ═══════════════════════════════════════════════════════════
    //  끓임 솥 3개 (중앙)
    // ═══════════════════════════════════════════════════════════

    private static List<BoilKettle> BuildBoilKettles(Transform breweryRoot, TMPro.TMP_FontAsset font)
    {
        Transform kettlesRoot = new GameObject("Boil_Kettles").transform;
        kettlesRoot.SetParent(breweryRoot, false);

        string[] names = { "Left", "Center", "Right" };
        string[] displayNames = { "왼쪽 솥", "가운데 솥", "오른쪽 솥" };
        float[] xs = { -5f, 0f, 5f };

        List<BoilKettle> kettles = new List<BoilKettle>();
        for (int i = 0; i < 3; i++)
            kettles.Add(CreateBoilKettle(kettlesRoot, $"Kettle_{names[i]}", displayNames[i], new Vector3(xs[i], 1f, 0f), font));
        return kettles;
    }

    private static BoilKettle CreateBoilKettle(Transform parent, string objectName, string displayName, Vector3 localPos, TMPro.TMP_FontAsset font)
    {
        GameObject root = new GameObject(objectName);
        root.transform.SetParent(parent, false);
        root.transform.localPosition = localPos;
        root.layer = LayerMask.NameToLayer("Interactable");

        CircleCollider2D col = root.AddComponent<CircleCollider2D>();
        col.radius = 1.4f;

        // 바깥 테두리(철) → 내용물(상태에 따라 색이 변함) → 하이라이트
        GameObject rim = CreateCircleSprite("Rim");
        rim.transform.SetParent(root.transform, false);
        rim.transform.localScale = new Vector3(3f, 3f, 1f);
        SpriteRenderer rimSr = rim.GetComponent<SpriteRenderer>();
        rimSr.color = new Color(0.3f, 0.31f, 0.35f);
        rimSr.sortingOrder = 1;

        GameObject content = CreateCircleSprite("Content");
        content.transform.SetParent(root.transform, false);
        content.transform.localScale = new Vector3(2.3f, 2.3f, 1f);
        SpriteRenderer contentSr = content.GetComponent<SpriteRenderer>();
        contentSr.color = new Color(0.22f, 0.22f, 0.25f);
        contentSr.sortingOrder = 2;

        GameObject shine = CreateCircleSprite("Shine");
        shine.transform.SetParent(root.transform, false);
        shine.transform.localPosition = new Vector3(-0.6f, 0.6f, 0f);
        shine.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
        SpriteRenderer shineSr = shine.GetComponent<SpriteRenderer>();
        shineSr.color = new Color(1f, 1f, 1f, 0.35f);
        shineSr.sortingOrder = 3;

        BoilKettle kettle = root.AddComponent<BoilKettle>();
        kettle.kettleName = displayName;
        TMPro.TextMeshPro label = BrewingUtil.CreateWorldLabel(root.transform, new Vector3(0f, 2.3f, 0f), font, 4f);
        kettle.SetVisuals(label, contentSr);
        return kettle;
    }

    // ═══════════════════════════════════════════════════════════
    //  이송 기계 (솥 아래, 배관으로 세 솥과 연결된 모양)
    // ═══════════════════════════════════════════════════════════

    private static void BuildTransferMachine(Transform breweryRoot, List<BoilKettle> kettles, List<FermentationTank> tanks, TMPro.TMP_FontAsset font)
    {
        Transform machineRoot = new GameObject("Transfer_Machine").transform;
        machineRoot.SetParent(breweryRoot, false);

        // 솥 아래에서 기계로 내려오는 배관
        foreach (BoilKettle kettle in kettles)
        {
            GameObject pipe = CreateQuadSprite("Pipe");
            pipe.transform.SetParent(machineRoot, false);
            pipe.transform.localPosition = new Vector3(kettle.transform.localPosition.x, -1.45f, 0f);
            pipe.transform.localScale = new Vector3(0.25f, 1.9f, 1f);
            SpriteRenderer pipeSr = pipe.GetComponent<SpriteRenderer>();
            pipeSr.color = new Color(0.4f, 0.4f, 0.45f);
            pipeSr.sortingOrder = 0;
        }

        GameObject body = CreateQuadSprite("Machine_Body");
        body.transform.SetParent(machineRoot, false);
        body.transform.localPosition = new Vector3(0f, -3.2f, 0f);
        body.transform.localScale = new Vector3(4.5f, 1.6f, 1f);
        body.layer = LayerMask.NameToLayer("Interactable");
        SpriteRenderer bodySr = body.GetComponent<SpriteRenderer>();
        bodySr.color = new Color(0.28f, 0.3f, 0.34f);
        bodySr.sortingOrder = 1;
        BoxCollider2D col = body.AddComponent<BoxCollider2D>();
        col.size = Vector2.one;

        // 조작 패널 느낌의 작은 램프 3개
        for (int i = 0; i < 3; i++)
        {
            GameObject lamp = CreateCircleSprite($"Lamp_{i + 1}");
            lamp.transform.SetParent(body.transform, false);
            lamp.transform.localPosition = new Vector3(-0.25f + 0.25f * i, 0.1f, 0f);
            lamp.transform.localScale = new Vector3(0.07f, 0.17f, 1f); // 몸통 스케일(4.5 x 1.6)을 보정해 실제로는 약 0.3의 원
            SpriteRenderer lampSr = lamp.GetComponent<SpriteRenderer>();
            lampSr.color = i == 0 ? new Color(0.4f, 0.9f, 0.45f) : new Color(0.9f, 0.7f, 0.25f);
            lampSr.sortingOrder = 2;
        }

        TransferMachine machine = body.AddComponent<TransferMachine>();
        machine.SetTargets(kettles, tanks);

        TMPro.TextMeshPro label = BrewingUtil.CreateWorldLabel(machineRoot, new Vector3(0f, -4.5f, 0f), font, 4f);
        label.text = "이송 기계";
    }

    // ═══════════════════════════════════════════════════════════
    //  재료 / 레시피 에셋 (없을 때만 생성)
    // ═══════════════════════════════════════════════════════════

    /// <summary>테스트용으로 인벤토리에 처음부터 넣어 줄 추가 재료(포도, 보리).</summary>
    private static ItemData[] BrewingExtraStock()
    {
        return new[]
        {
            GetOrCreateBrewItem("Item_Grape", "crop_grape", "포도", ItemType.Crop, "와인의 재료가 되는 포도입니다."),
            GetOrCreateBrewItem("Item_Barley", "crop_barley", "보리", ItemType.Crop, "위스키의 재료가 되는 보리입니다."),
        };
    }

    private static void EnsureBrewingAssets()
    {
        EnsureFolderExists(ItemsFolder);
        EnsureFolderExists(RecipesFolder);

        ItemData wheat = GetOrCreateWheatAsset();
        ItemData hop = GetOrCreateHopAsset();
        ItemData grape = GetOrCreateBrewItem("Item_Grape", "crop_grape", "포도", ItemType.Crop, "와인의 재료가 되는 포도입니다.");
        ItemData barley = GetOrCreateBrewItem("Item_Barley", "crop_barley", "보리", ItemType.Crop, "위스키의 재료가 되는 보리입니다.");

        ItemData beer = GetOrCreateBrewItem("Item_Beer", "bev_beer", "맥주", ItemType.Beverage, "밀과 홉으로 빚은 맥주입니다.", 60, 30);
        ItemData wine = GetOrCreateBrewItem("Item_Wine", "bev_wine", "와인", ItemType.Beverage, "포도로 빚은 와인입니다.", 90, 45);
        ItemData whiskey = GetOrCreateBrewItem("Item_Whiskey", "bev_whiskey", "위스키", ItemType.Beverage, "보리로 빚은 위스키입니다.", 140, 70);

        GetOrCreateRecipe("Recipe_Beer", "recipe_beer", "맥주", BrewCategory.Beer,
            "밀의 단맛과 홉의 쌉쌀함이 어우러진 기본 맥주.",
            new[] { Req(wheat, 3), Req(hop, 2) }, 20f, 40f, beer, 3);

        GetOrCreateRecipe("Recipe_Wine", "recipe_wine", "와인", BrewCategory.Wine,
            "포도를 눌러 발효한 달콤한 와인.",
            new[] { Req(grape, 5) }, 15f, 60f, wine, 3);

        GetOrCreateRecipe("Recipe_Whiskey", "recipe_whiskey", "위스키", BrewCategory.Whiskey,
            "보리와 밀을 오래 끓여 만든 독한 술.",
            new[] { Req(barley, 4), Req(wheat, 2) }, 25f, 90f, whiskey, 2);

        AssetDatabase.SaveAssets();
    }

    private static IngredientRequirement Req(ItemData item, int amount)
    {
        return new IngredientRequirement { item = item, amount = amount };
    }

    private static ItemData GetOrCreateBrewItem(string fileName, string id, string displayName, ItemType type, string description, int buyPrice = 20, int sellPrice = 10)
    {
        EnsureFolderExists(ItemsFolder);
        string path = $"{ItemsFolder}/{fileName}.asset";

        ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (item != null) return item; // 이미 있으면(수정했을 수 있으므로) 그대로 둔다

        item = ScriptableObject.CreateInstance<ItemData>();
        item.itemID = id;
        item.itemName = displayName;
        item.itemType = type;
        item.maxStack = type == ItemType.Beverage ? 20 : 99;
        item.buyPrice = buyPrice;
        item.sellPrice = sellPrice;
        item.description = description;
        item.icon = GetOrCreateCircleSprite(); // 임시 아이콘
        AssetDatabase.CreateAsset(item, path);
        return item;
    }

    private static BrewRecipe GetOrCreateRecipe(string fileName, string id, string displayName, BrewCategory category, string description,
        IngredientRequirement[] ingredients, float boilSeconds, float fermentSeconds, ItemData result, int resultAmount)
    {
        EnsureFolderExists(RecipesFolder);
        string path = $"{RecipesFolder}/{fileName}.asset";

        BrewRecipe recipe = AssetDatabase.LoadAssetAtPath<BrewRecipe>(path);
        if (recipe != null) return recipe; // 이미 있으면 그대로 둔다 (밸런스를 직접 수정했을 수 있음)

        recipe = ScriptableObject.CreateInstance<BrewRecipe>();
        recipe.recipeId = id;
        recipe.displayName = displayName;
        recipe.category = category;
        recipe.description = description;
        recipe.ingredients = new List<IngredientRequirement>(ingredients);
        recipe.boilSeconds = boilSeconds;
        recipe.fermentSeconds = fermentSeconds;
        recipe.resultItem = result;
        recipe.resultAmount = resultAmount;
        AssetDatabase.CreateAsset(recipe, path);
        return recipe;
    }
}
