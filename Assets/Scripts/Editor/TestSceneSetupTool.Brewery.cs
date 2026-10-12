using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 지하 양조장(Brewery_Basement) 전용 생성 코드. 양조장 작업이 TestSceneSetupTool.cs와 겹쳐
// 충돌하지 않도록 partial 클래스의 별도 파일로 분리했다.
public static partial class TestSceneSetupTool
{
    // 바닥 범위 (Brewery_Basement 로컬 좌표). 위쪽 벽(y=8)은 그대로 두고 좌우와 아래로 넓혔다: 32 x 22.
    private const float BreweryLeft = -16f;
    private const float BreweryRight = 16f;
    private const float BreweryTop = 8f;
    private const float BreweryBottom = -14f;
    private const float BreweryWidth = BreweryRight - BreweryLeft;
    private const float BreweryHeight = BreweryTop - BreweryBottom;
    private const float BreweryCenterX = (BreweryLeft + BreweryRight) * 0.5f;
    private const float BreweryCenterY = (BreweryTop + BreweryBottom) * 0.5f;

    // 계단(위층 펍으로): 오른쪽 위 모서리
    private static readonly Vector2 BreweryStairsCenter = new Vector2(15f, 7f);
    private static readonly Vector2 BreweryStairsSize = new Vector2(2f, 2f);

    private const float TankWidth = 2f;    // 발효통 가로 폭
    private const float TankDepth = 2.5f;  // 발효통 세로 길이
    private const float TankGap = 0.1f;    // 그림 폭을 살짝 줄이는 값
    private const float TankPitch = 3f;    // 발효통 중심 사이 간격 (통 사이에 1칸쯤 빈 공간이 생긴다)

    // 컨베이어 벨트: 벽과 발효통 사이를 지난다 (벽에 붙어 있고, 발효통은 그만큼 방 안쪽으로 나와 있다)
    private const float BeltWidth = 1.2f;
    private const float BeltWallGap = 0.1f;                                   // 벽과 벨트 사이
    private const float BeltTankGap = 0.2f;                                   // 벨트와 발효통 사이
    private const float BeltNorthY = BreweryTop - BeltWallGap - BeltWidth * 0.5f;       // 7.3
    private const float BeltSouthY = BreweryBottom + BeltWallGap + BeltWidth * 0.5f;    // -13.3
    private const float TankNorthY = BeltNorthY - BeltWidth * 0.5f - BeltTankGap - TankDepth * 0.5f;  // 5.25
    private const float TankSouthY = BeltSouthY + BeltWidth * 0.5f + BeltTankGap + TankDepth * 0.5f;  // -11.25

    // 육교(왼쪽에서 아래 벨트와 위 벨트를 잇는 높은 벨트). 서쪽 벽에서 조금 떨어져 있고 밑으로 걸어 다닐 수 있다.
    private const float BridgeX = -14f;

    // 술통 승강기: 위쪽 벽 오른쪽, 마지막 발효통과 계단 사이. 사람이 타는 크기가 아니라 술통 하나가 딱 들어가는 크기.
    private const float KegLiftX = 12.5f;
    private const float KegLiftWidth = 1.8f;
    private const float KegLiftDepth = 2.2f;

    // 발효통 가로 위치: 육교 오른쪽부터 일정 간격으로. 위쪽 줄은 승강기 앞에서 끝나고, 아래쪽 줄은 오른쪽 벽까지 간다.
    private const float TankFirstX = -11f;
    private const int NorthTankCount = 8;  // x -11 ~ 10
    private const int SouthTankCount = 9;  // x -11 ~ 13

    private const string ItemsFolder = "Assets/Resources/Items";
    private const string RecipesFolder = "Assets/Resources/Recipes";

    /// <summary>
    /// 양조장 전체를 만든다: 벽 쪽 컨베이어 벨트와 술통 승강기, 그 앞의 발효통, 중앙의 끓임 솥 3개,
    /// (보이지 않는) 이송 시스템, 양조 UI 매니저. 재료/레시피 에셋도 없으면 만든다(있으면 건드리지 않음).
    /// </summary>
    private static void BuildBrewery(Transform breweryRoot)
    {
        EnsureBrewingAssets();
        TMPro.TMP_FontAsset font = LoadFont();

        BuildBreweryConveyor(breweryRoot);
        List<FermentationTank> tanks = BuildBreweryTanks(breweryRoot, font);
        List<BoilKettle> kettles = BuildBoilKettles(breweryRoot, font);
        BuildTransferSystem(breweryRoot, kettles, tanks);

        GameObject uiManager = new GameObject("BrewingUIManager");
        uiManager.transform.SetParent(breweryRoot, false);
        uiManager.AddComponent<BrewingUIManager>().SetFont(font);
    }

    // ═══════════════════════════════════════════════════════════
    //  발효통 (벽을 따라 벽에서 벽까지)
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// 발효통을 위쪽 줄과 아래쪽 줄에 일정 간격으로 넓게 놓는다 (통 사이에 빈 공간이 있다).
    /// 벽과 발효통 사이로 컨베이어 벨트가 지나가므로, 발효통은 벽에서 벨트 폭만큼 떨어져 있다.
    /// 위쪽 줄(T)은 승강기 앞에서 끝나고, 아래쪽 줄(B)은 오른쪽 벽까지 간다. 왼쪽 끝은 육교 자리라 비워 둔다.
    /// </summary>
    private static List<FermentationTank> BuildBreweryTanks(Transform breweryRoot, TMPro.TMP_FontAsset font)
    {
        Transform tanksRoot = new GameObject("Brew_Tanks").transform;
        tanksRoot.SetParent(breweryRoot, false);

        List<FermentationTank> result = new List<FermentationTank>();

        for (int i = 0; i < NorthTankCount; i++)
        {
            string id = $"T{i + 1:00}";
            result.Add(CreateBrewTank(tanksRoot, $"Tank_{id}", id, new Vector3(TankFirstX + TankPitch * i, TankNorthY, 0f), true, font));
        }
        for (int i = 0; i < SouthTankCount; i++)
        {
            string id = $"B{i + 1:00}";
            result.Add(CreateBrewTank(tanksRoot, $"Tank_{id}", id, new Vector3(TankFirstX + TankPitch * i, TankSouthY, 0f), false, font));
        }

        return result;
    }

    // ═══════════════════════════════════════════════════════════
    //  컨베이어 벨트 + 술통 승강기 (지금은 모양만. 술통 이동 연출은 다음 단계에서 붙인다)
    // ═══════════════════════════════════════════════════════════

    private const int BeltFloorOrder = 0;   // 바닥 벨트: 바닥(-10) 위, 발효통(1)과 플레이어(5) 아래
    private const int BridgeOrder = 8;      // 육교: 플레이어(5) 위 → 플레이어가 밑으로 지나가면 가려진다

    private static readonly Color BeltBaseColor = new Color(0.13f, 0.13f, 0.15f);
    private static readonly Color BeltRailColor = new Color(0.42f, 0.43f, 0.47f);
    private static readonly Color BeltStripeColor = new Color(0.26f, 0.26f, 0.30f);
    private static readonly Color BeltPlateColor = new Color(0.32f, 0.33f, 0.37f);

    /// <summary>
    /// 술통이 지나가는 길:
    ///   아래쪽 벨트(오른쪽 → 왼쪽, 남쪽 벽에 붙음) → 왼쪽 육교(아래 → 위, 밑으로 걸어 다닐 수 있음)
    ///   → 위쪽 벨트(왼쪽 → 오른쪽, 북쪽 벽에 붙음) → 술통 승강기(계단 왼쪽).
    /// 벨트에는 충돌이 없어서 밟고 지나갈 수 있다. 승강기만 단단한 물체다.
    /// 이동 연출이 쓸 경로 점은 Conveyor_Path 아래에 순서대로 둔다.
    /// </summary>
    private static void BuildBreweryConveyor(Transform breweryRoot)
    {
        Transform conveyor = new GameObject("Conveyor").transform;
        conveyor.SetParent(breweryRoot, false);

        float liftLeft = KegLiftX - KegLiftWidth * 0.5f;

        // 아래쪽 벨트: 오른쪽 벽에서 육교까지
        CreateBeltRun(conveyor, "Belt_South", new Vector2(BreweryRight - 0.1f, BeltSouthY), new Vector2(BridgeX, BeltSouthY), BeltFloorOrder);
        // 위쪽 벨트: 육교에서 승강기 입구까지
        CreateBeltRun(conveyor, "Belt_North", new Vector2(BridgeX, BeltNorthY), new Vector2(liftLeft, BeltNorthY), BeltFloorOrder);

        // 육교: 바닥에 그림자를 깔고, 그 위에 플레이어보다 앞에 그려지는 벨트를 얹는다
        float bridgeLength = BeltNorthY - BeltSouthY;
        float bridgeMidY = (BeltNorthY + BeltSouthY) * 0.5f;
        CreateFrontPiece(conveyor, "Bridge_Shadow", new Vector2(BridgeX + 0.35f, bridgeMidY - 0.2f),
            new Vector2(BeltWidth + 0.3f, bridgeLength), new Color(0f, 0f, 0f, 0.28f), BeltFloorOrder);
        CreateBeltRun(conveyor, "Belt_Bridge", new Vector2(BridgeX, BeltSouthY), new Vector2(BridgeX, BeltNorthY), BridgeOrder);

        // 육교를 받치는 기둥 (양 끝과 중간). 가늘어서 길을 막지 않고, 충돌도 없다.
        foreach (float t in new[] { 0.08f, 0.36f, 0.64f, 0.92f })
        {
            float y = Mathf.Lerp(BeltSouthY, BeltNorthY, t);
            CreateFrontPiece(conveyor, "Bridge_Pillar", new Vector2(BridgeX - BeltWidth * 0.5f - 0.08f, y), new Vector2(0.16f, 0.5f), BeltRailColor, BridgeOrder + 1);
            CreateFrontPiece(conveyor, "Bridge_Pillar", new Vector2(BridgeX + BeltWidth * 0.5f + 0.08f, y), new Vector2(0.16f, 0.5f), BeltRailColor, BridgeOrder + 1);
        }

        // 모서리 판: 벨트가 꺾이는 두 곳 (육교로 올라가고 내려오는 자리)
        CreateFrontPiece(conveyor, "Corner_SouthWest", new Vector2(BridgeX, BeltSouthY), new Vector2(BeltWidth + 0.3f, BeltWidth + 0.3f), BeltPlateColor, BridgeOrder + 1);
        CreateFrontPiece(conveyor, "Corner_NorthWest", new Vector2(BridgeX, BeltNorthY), new Vector2(BeltWidth + 0.3f, BeltWidth + 0.3f), BeltPlateColor, BridgeOrder + 1);

        BuildKegLift(conveyor);

        // 이동 연출용 경로 점 (순서대로)
        Transform path = new GameObject("Conveyor_Path").transform;
        path.SetParent(conveyor, false);
        AddPathPoint(path, "P0_SouthStart", new Vector2(BreweryRight - 0.7f, BeltSouthY));
        AddPathPoint(path, "P1_SouthWestCorner", new Vector2(BridgeX, BeltSouthY));
        AddPathPoint(path, "P2_NorthWestCorner", new Vector2(BridgeX, BeltNorthY));
        AddPathPoint(path, "P3_LiftEntry", new Vector2(KegLiftX, BeltNorthY));
    }

    private static void AddPathPoint(Transform parent, string name, Vector2 localPos)
    {
        Transform point = new GameObject(name).transform;
        point.SetParent(parent, false);
        point.localPosition = new Vector3(localPos.x, localPos.y, 0f);
    }

    /// <summary>
    /// 가로 또는 세로로 곧은 벨트 한 구간: 어두운 바탕 + 양쪽 난간 + 일정 간격의 가로줄(굴림대 느낌).
    /// 충돌은 넣지 않는다.
    /// </summary>
    private static void CreateBeltRun(Transform parent, string name, Vector2 from, Vector2 to, int order)
    {
        Transform run = new GameObject(name).transform;
        run.SetParent(parent, false);

        bool horizontal = Mathf.Abs(to.x - from.x) >= Mathf.Abs(to.y - from.y);
        float length = horizontal ? Mathf.Abs(to.x - from.x) : Mathf.Abs(to.y - from.y);
        Vector2 mid = (from + to) * 0.5f;

        Vector2 Size(float along, float across) => horizontal ? new Vector2(along, across) : new Vector2(across, along);
        Vector2 Offset(float along, float across) => horizontal ? new Vector2(along, across) : new Vector2(across, along);

        CreateFrontPiece(run, "Base", mid, Size(length, BeltWidth), BeltBaseColor, order);

        // 굴림대 줄무늬
        const float StripeSpacing = 0.8f;
        int stripes = Mathf.Max(1, Mathf.FloorToInt(length / StripeSpacing));
        for (int i = 0; i < stripes; i++)
        {
            float along = -length * 0.5f + StripeSpacing * (i + 0.5f);
            CreateFrontPiece(run, "Stripe", mid + Offset(along, 0f), Size(0.12f, BeltWidth - 0.3f), BeltStripeColor, order + 1);
        }

        // 양쪽 난간
        float railOffset = BeltWidth * 0.5f - 0.06f;
        CreateFrontPiece(run, "Rail_A", mid + Offset(0f, railOffset), Size(length, 0.12f), BeltRailColor, order + 1);
        CreateFrontPiece(run, "Rail_B", mid + Offset(0f, -railOffset), Size(length, 0.12f), BeltRailColor, order + 1);
    }

    /// <summary>
    /// 술통 승강기. 위쪽 벽에 붙은 작은 금속 상자이고, 왼쪽으로 위쪽 벨트가 들어온다.
    /// 술통 하나가 들어가는 크기라 사람은 탈 수 없다 (통째로 충돌 물체).
    /// </summary>
    private static void BuildKegLift(Transform parent)
    {
        float centerY = BreweryTop - KegLiftDepth * 0.5f;

        GameObject lift = CreateQuadSprite("Keg_Lift");
        lift.transform.SetParent(parent, false);
        lift.transform.localPosition = new Vector3(KegLiftX, centerY, 0f);
        lift.transform.localScale = new Vector3(KegLiftWidth, KegLiftDepth, 1f);
        SpriteRenderer sr = lift.GetComponent<SpriteRenderer>();
        sr.color = new Color(0.30f, 0.31f, 0.35f); // 금속 틀
        sr.sortingOrder = 1;
        lift.AddComponent<BoxCollider2D>().size = Vector2.one;

        // 장식은 스케일이 1인 부모 아래에 둔다 (찌그러지지 않게)
        Transform deco = new GameObject("Keg_Lift_Deco").transform;
        deco.SetParent(parent, false);

        // 안쪽 어두운 통로 + 좌우로 열리는 문 두 짝 (다음 단계에서 문을 움직인다)
        CreateFrontPiece(deco, "Shaft", new Vector2(KegLiftX, centerY - 0.1f), new Vector2(KegLiftWidth - 0.4f, KegLiftDepth - 0.6f), new Color(0.06f, 0.06f, 0.08f), 2);
        float doorWidth = (KegLiftWidth - 0.4f) * 0.5f;
        CreateFrontPiece(deco, "Door_Left", new Vector2(KegLiftX - doorWidth * 0.5f, centerY - 0.1f), new Vector2(doorWidth - 0.04f, KegLiftDepth - 0.6f), new Color(0.50f, 0.51f, 0.56f), 3);
        CreateFrontPiece(deco, "Door_Right", new Vector2(KegLiftX + doorWidth * 0.5f, centerY - 0.1f), new Vector2(doorWidth - 0.04f, KegLiftDepth - 0.6f), new Color(0.46f, 0.47f, 0.52f), 3);

        // 위쪽 표시등 (지금은 꺼진 색)
        CreateFrontPiece(deco, "Indicator", new Vector2(KegLiftX, BreweryTop - 0.2f), new Vector2(0.5f, 0.16f), new Color(0.45f, 0.12f, 0.10f), 4);
        // 노란/검정 경고 띠 (아래쪽)
        for (int i = 0; i < 6; i++)
        {
            float x = KegLiftX - KegLiftWidth * 0.5f + 0.15f + i * ((KegLiftWidth - 0.3f) / 5f);
            Color c = i % 2 == 0 ? new Color(0.95f, 0.78f, 0.15f) : new Color(0.10f, 0.10f, 0.10f);
            CreateFrontPiece(deco, "Hazard", new Vector2(x, BreweryTop - KegLiftDepth + 0.12f), new Vector2((KegLiftWidth - 0.3f) / 5f, 0.14f), c, 4);
        }
    }

    /// <summary>
    /// 구리빛 발효통 하나. 몸통(충돌 + FermentationTank) + 벽 쪽 어두운 띠 + 하이라이트 + 방 쪽 밸브.
    /// 현재 상태는 방 쪽(통로 쪽) 바닥에 글자로 항상 표시한다.
    /// </summary>
    private static FermentationTank CreateBrewTank(Transform parent, string objectName, string tankId, Vector3 localPos, bool isTopRow, TMPro.TMP_FontAsset font)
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
        tank.tankId = tankId; // 표시 이름은 현재 언어로 만들어진다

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
        string[] nameKeys = { "brew_kettle_left", "brew_kettle_center", "brew_kettle_right" }; // 번역 키
        float[] xs = { -6f, 0f, 6f };
        float kettleY = BreweryCenterY; // 위/아래 발효통 줄 사이 한가운데

        List<BoilKettle> kettles = new List<BoilKettle>();
        for (int i = 0; i < 3; i++)
            kettles.Add(CreateBoilKettle(kettlesRoot, $"Kettle_{names[i]}", nameKeys[i], new Vector3(xs[i], kettleY, 0f), font));
        return kettles;
    }

    private static BoilKettle CreateBoilKettle(Transform parent, string objectName, string nameKey, Vector3 localPos, TMPro.TMP_FontAsset font)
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
        kettle.nameKey = nameKey;
        // 상태 글자는 솥 원(내용물 원 지름 2.3) 안쪽 한가운데에 보인다. 줄이 많거나 길면 글자 크기가 자동으로 줄어든다.
        TMPro.TextMeshPro label = BrewingUtil.CreateWorldLabel(root.transform, Vector3.zero, font, 3f);
        label.rectTransform.sizeDelta = new Vector2(2.0f, 1.6f);
        label.enableAutoSizing = true;
        label.fontSizeMin = 1.2f;
        label.fontSizeMax = 3f;
        kettle.SetVisuals(label, contentSr);
        return kettle;
    }

    // ═══════════════════════════════════════════════════════════
    //  이송 시스템 (화면에 보이는 기계 없음)
    // ═══════════════════════════════════════════════════════════

    // 이송은 솥 UI에서 발효통을 골라 실행한다. 화면에는 아무것도 그리지 않고 로직 컴포넌트만 둔다.
    // (이송 연출은 천장에서 호스가 솥과 발효통으로 내려오는 방식으로 따로 넣을 예정)
    private static void BuildTransferSystem(Transform breweryRoot, List<BoilKettle> kettles, List<FermentationTank> tanks)
    {
        GameObject obj = new GameObject("Transfer_System");
        obj.transform.SetParent(breweryRoot, false);
        obj.AddComponent<TransferMachine>().SetTargets(kettles, tanks);
    }

    // ═══════════════════════════════════════════════════════════
    //  재료 / 레시피 에셋 (없을 때만 생성)
    // ═══════════════════════════════════════════════════════════

    /// <summary>테스트용으로 인벤토리에 처음부터 넣어 줄 추가 재료(포도, 보리).</summary>
    private static ItemData[] BrewingExtraStock()
    {
        return new[]
        {
            GrapeItem(),
            BarleyItem(),
        };
    }

    private static void EnsureBrewingAssets()
    {
        EnsureFolderExists(ItemsFolder);
        EnsureFolderExists(RecipesFolder);

        ItemData wheat = GetOrCreateWheatAsset();
        ItemData hop = GetOrCreateHopAsset();
        ItemData grape = GrapeItem();
        ItemData barley = BarleyItem();

        ItemData beer = GetOrCreateBrewItem("Item_Beer", "bev_beer", "맥주", ItemType.Beverage, "밀과 홉으로 빚은 맥주입니다.", new Color(0.95f, 0.70f, 0.20f), true, 60, 30);
        ItemData wine = GetOrCreateBrewItem("Item_Wine", "bev_wine", "와인", ItemType.Beverage, "포도로 빚은 와인입니다.", new Color(0.62f, 0.12f, 0.28f), true, 90, 45);
        ItemData whiskey = GetOrCreateBrewItem("Item_Whiskey", "bev_whiskey", "위스키", ItemType.Beverage, "보리로 빚은 위스키입니다.", new Color(0.72f, 0.40f, 0.14f), true, 140, 70);

        GetOrCreateRecipe("Recipe_Beer", "recipe_beer", "맥주", BrewCategory.Beer,
            "밀의 단맛과 홉의 쌉쌀함이 어우러진 기본 맥주.",
            new[] { Req(wheat, 3), Req(hop, 2) }, 24f, beer, 3);

        GetOrCreateRecipe("Recipe_Wine", "recipe_wine", "와인", BrewCategory.Wine,
            "포도를 눌러 발효한 달콤한 와인.",
            new[] { Req(grape, 5) }, 48f, wine, 3);

        GetOrCreateRecipe("Recipe_Whiskey", "recipe_whiskey", "위스키", BrewCategory.Whiskey,
            "보리와 밀을 오래 끓여 만든 독한 술.",
            new[] { Req(barley, 4), Req(wheat, 2) }, 72f, whiskey, 2);

        AssetDatabase.SaveAssets();
    }

    private static IngredientRequirement Req(ItemData item, int amount)
    {
        return new IngredientRequirement { item = item, amount = amount };
    }

    private static ItemData GrapeItem()
    {
        return GetOrCreateBrewItem("Item_Grape", "crop_grape", "포도", ItemType.Crop, "와인의 재료가 되는 포도입니다.",
            new Color(0.55f, 0.30f, 0.75f), false);
    }

    private static ItemData BarleyItem()
    {
        return GetOrCreateBrewItem("Item_Barley", "crop_barley", "보리", ItemType.Crop, "위스키의 재료가 되는 보리입니다.",
            new Color(0.85f, 0.72f, 0.40f), false);
    }

    private static ItemData GetOrCreateBrewItem(string fileName, string id, string displayName, ItemType type, string description,
        Color iconColor, bool bottleIcon, int buyPrice = 20, int sellPrice = 10)
    {
        EnsureFolderExists(ItemsFolder);
        string path = $"{ItemsFolder}/{fileName}.asset";
        Sprite icon = GetOrCreateBrewIcon("Icon_" + id, iconColor, bottleIcon);

        ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (item != null)
        {
            // 이미 있으면(수정했을 수 있으므로) 그대로 두되, 아이콘이 없거나 임시 흰 원이면 전용 아이콘으로 바꾼다
            if (item.icon == null || item.icon == GetOrCreateCircleSprite())
            {
                item.icon = icon;
                EditorUtility.SetDirty(item);
            }
            return item;
        }

        item = ScriptableObject.CreateInstance<ItemData>();
        item.itemID = id;
        item.itemName = displayName;
        item.itemType = type;
        item.maxStack = type == ItemType.Beverage ? 20 : 99;
        item.buyPrice = buyPrice;
        item.sellPrice = sellPrice;
        item.description = description;
        item.icon = icon;
        AssetDatabase.CreateAsset(item, path);
        return item;
    }

    /// <summary>
    /// 양조 아이템용 32x32 임시 아이콘을 만든다(있으면 그대로 로드). 작물은 색 있는 열매, 술은 병 모양.
    /// </summary>
    private static Sprite GetOrCreateBrewIcon(string fileName, Color color, bool bottle)
    {
        string path = SpriteFolder + "/" + fileName + ".png";
        Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null) return existing;

        EnsureFolder(SpriteFolder);

        const int S = 32;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color dark = new Color(color.r * 0.55f, color.g * 0.55f, color.b * 0.55f, 1f);
        Color light = Color.Lerp(color, Color.white, 0.55f);
        Color glass = new Color(0.20f, 0.30f, 0.22f, 1f);

        Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                Color c = clear;
                if (bottle)
                {
                    bool body = x >= 9 && x <= 22 && y >= 3 && y <= 18;
                    bool shoulder = x >= 11 && x <= 20 && y >= 19 && y <= 21;
                    bool neck = x >= 13 && x <= 18 && y >= 22 && y <= 26;
                    bool cap = x >= 13 && x <= 18 && y >= 27 && y <= 29;

                    if (cap) c = dark;
                    else if (neck || shoulder) c = glass;
                    else if (body)
                    {
                        bool edge = x == 9 || x == 22 || y == 3 || y == 18;
                        c = edge ? glass : color;                 // 병 테두리 안에 술 색
                        if (x == 11 && y >= 6 && y <= 15) c = light; // 반짝임
                    }
                }
                else
                {
                    float dx = x - 15.5f;
                    float dy = y - 14.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= 12.5f) c = d > 11f ? dark : color;

                    float hx = x - 11f;
                    float hy = y - 19f;
                    if (hx * hx + hy * hy <= 6f) c = light;       // 반짝임

                    if (x >= 15 && x <= 16 && y >= 27 && y <= 30) c = new Color(0.30f, 0.45f, 0.20f, 1f); // 꼭지
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();

        SaveTextureAsSprite(tex, path, S);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static BrewRecipe GetOrCreateRecipe(string fileName, string id, string displayName, BrewCategory category, string description,
        IngredientRequirement[] ingredients, float fermentHours, ItemData result, int resultAmount)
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
        recipe.fermentHours = fermentHours; // 끓이는 시간은 모든 술이 게임 1시간으로 고정 (BrewRecipe.BoilHours)
        recipe.resultItem = result;
        recipe.resultAmount = resultAmount;
        AssetDatabase.CreateAsset(recipe, path);
        return recipe;
    }
}
