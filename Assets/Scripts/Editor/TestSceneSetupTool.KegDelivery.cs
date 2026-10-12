using UnityEngine;

// 술통 배송 설비 생성 코드: 지하 양조장의 컨베이어 벨트와 술통 승강기, 펍의 벽 벨트/승강기 문/술통 선반,
// 그리고 이 둘을 잇는 KegDeliverySystem. 다른 파일과 겹쳐 충돌하지 않게 partial 파일로 분리했다.
public static partial class TestSceneSetupTool
{
    // ═══════════════════════════════════════════════════════════
    //  공통
    // ═══════════════════════════════════════════════════════════

    private const int BeltFloorOrder = 0;   // 바닥 벨트: 바닥(-10) 위, 발효통(1)과 플레이어(5) 아래
    private const int BridgeOrder = 8;      // 육교: 플레이어(5) 위 → 플레이어가 밑으로 지나가면 가려진다

    private static readonly Color BeltBaseColor = new Color(0.13f, 0.13f, 0.15f);
    private static readonly Color BeltRailColor = new Color(0.42f, 0.43f, 0.47f);
    private static readonly Color BeltStripeColor = new Color(0.30f, 0.30f, 0.35f);
    private static readonly Color BeltPlateColor = new Color(0.32f, 0.33f, 0.37f);
    private static readonly Color LiftMetalColor = new Color(0.34f, 0.35f, 0.39f);
    private static readonly Color LiftDoorColor = new Color(0.52f, 0.53f, 0.58f);
    private static readonly Color LiftDarkColor = new Color(0.06f, 0.06f, 0.08f);
    private static readonly Color LampOffColor = new Color(0.45f, 0.12f, 0.10f);

    // 펍 쪽을 먼저 만들고 양조장을 나중에 만들기 때문에, 펍에서 만든 것들을 여기에 기억해 두었다가 시스템에 연결한다
    private static BarKegShelf builtKegShelf;
    private static Transform builtPubHatchPoint;
    private static Transform builtPubHatchDoor;
    private static SpriteRenderer builtPubHatchLamp;
    private static BeltScroller builtPubBelt;
    private static Transform builtPubArmTop;

    // 양조장 쪽에서 만든 것들
    private static BeltScroller builtSouthBelt;
    private static BeltScroller builtBridgeBelt;
    private static BeltScroller builtNorthBelt;
    private static Transform builtSouthWestCorner;
    private static Transform builtNorthWestCorner;
    private static Transform builtLiftPoint;
    private static Transform builtLiftDoor;
    private static SpriteRenderer builtLiftLamp;

    // 색 있는 사각형 조각 하나 (충돌 없음). CreateFrontPiece와 같지만 만든 오브젝트를 돌려준다.
    private static GameObject CreateKegStationPiece(Transform parent, string name, Vector2 center, Vector2 size, Color color, int order)
    {
        GameObject piece = CreateQuadSprite(name);
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = new Vector3(center.x, center.y, 0f);
        piece.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = piece.GetComponent<SpriteRenderer>();
        sr.color = color;
        sr.sortingOrder = order;
        return piece;
    }

    private static Transform CreateMarker(Transform parent, string name, Vector2 localPos)
    {
        Transform marker = new GameObject(name).transform;
        marker.SetParent(parent, false);
        marker.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        return marker;
    }

    /// <summary>
    /// 가로 또는 세로로 곧은 벨트 한 구간: 어두운 바탕 + 양쪽 난간 + 일정 간격의 줄무늬(굴림대).
    /// 줄무늬는 BeltScroller가 진행 방향으로 움직인다. from → to가 술통이 가는 방향이다. 충돌은 넣지 않는다.
    /// </summary>
    private static BeltScroller CreateBeltRun(Transform parent, string name, Vector2 from, Vector2 to, float width, int order)
    {
        bool horizontal = Mathf.Abs(to.x - from.x) >= Mathf.Abs(to.y - from.y);
        float length = horizontal ? Mathf.Abs(to.x - from.x) : Mathf.Abs(to.y - from.y);
        float direction = horizontal ? Mathf.Sign(to.x - from.x) : Mathf.Sign(to.y - from.y);
        Vector2 mid = (from + to) * 0.5f;

        // 구간의 한가운데에 부모를 두고, 조각들은 그 기준의 로컬 좌표로 놓는다 (BeltScroller가 이 기준으로 줄무늬를 돌린다)
        Transform run = new GameObject(name).transform;
        run.SetParent(parent, false);
        run.localPosition = new Vector3(mid.x, mid.y, 0f);

        Vector2 Size(float along, float across) => horizontal ? new Vector2(along, across) : new Vector2(across, along);
        Vector2 Offset(float along, float across) => horizontal ? new Vector2(along, across) : new Vector2(across, along);

        CreateKegStationPiece(run, "Base", Vector2.zero, Size(length, width), BeltBaseColor, order);

        const float StripeSpacing = 0.8f;
        int stripeCount = Mathf.Max(1, Mathf.RoundToInt(length / StripeSpacing));
        float spacing = length / stripeCount; // 끝에서 끝으로 넘어갈 때 간격이 어긋나지 않게 길이에 딱 맞춘다
        Transform[] stripes = new Transform[stripeCount];
        for (int i = 0; i < stripeCount; i++)
        {
            float along = -length * 0.5f + spacing * (i + 0.5f);
            stripes[i] = CreateKegStationPiece(run, "Stripe", Offset(along, 0f), Size(0.12f, width - 0.3f), BeltStripeColor, order + 1).transform;
        }

        float railOffset = width * 0.5f - 0.06f;
        CreateKegStationPiece(run, "Rail_A", Offset(0f, railOffset), Size(length, 0.12f), BeltRailColor, order + 2);
        CreateKegStationPiece(run, "Rail_B", Offset(0f, -railOffset), Size(length, 0.12f), BeltRailColor, order + 2);

        BeltScroller scroller = run.gameObject.AddComponent<BeltScroller>();
        scroller.Setup(horizontal, length, direction, stripes);
        return scroller;
    }

    // ═══════════════════════════════════════════════════════════
    //  지하 양조장: 컨베이어 벨트 + 술통 승강기
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// 술통이 지나가는 길:
    ///   아래쪽 벨트(오른쪽 → 왼쪽, 남쪽 벽에 붙음) → 왼쪽 육교(아래 → 위, 밑으로 걸어 다닐 수 있음)
    ///   → 위쪽 벨트(왼쪽 → 오른쪽, 북쪽 벽에 붙음) → 술통 승강기(계단 왼쪽).
    /// 벨트에는 충돌이 없어서 밟고 지나갈 수 있다. 승강기만 단단한 물체다.
    /// </summary>
    private static void BuildBreweryConveyor(Transform breweryRoot)
    {
        Transform conveyor = new GameObject("Conveyor").transform;
        conveyor.SetParent(breweryRoot, false);

        // 아래쪽 벨트: 오른쪽 벽에서 육교까지 (오른쪽 → 왼쪽)
        builtSouthBelt = CreateBeltRun(conveyor, "Belt_South",
            new Vector2(BreweryRight - 0.1f, BeltSouthY), new Vector2(BridgeX, BeltSouthY), BeltWidth, BeltFloorOrder);
        // 위쪽 벨트: 육교에서 승강기 안까지 (왼쪽 → 오른쪽). 승강기 입구가 이 벨트를 바라본다.
        builtNorthBelt = CreateBeltRun(conveyor, "Belt_North",
            new Vector2(BridgeX, BeltNorthY), new Vector2(KegLiftX + KegLiftWidth * 0.5f - 0.2f, BeltNorthY), BeltWidth, BeltFloorOrder);

        // 육교: 바닥에 그림자를 깔고, 그 위에 플레이어보다 앞에 그려지는 벨트를 얹는다 (아래 → 위)
        float bridgeLength = BeltNorthY - BeltSouthY;
        float bridgeMidY = (BeltNorthY + BeltSouthY) * 0.5f;
        CreateKegStationPiece(conveyor, "Bridge_Shadow", new Vector2(BridgeX + 0.35f, bridgeMidY - 0.2f),
            new Vector2(BeltWidth + 0.3f, bridgeLength), new Color(0f, 0f, 0f, 0.28f), BeltFloorOrder);
        builtBridgeBelt = CreateBeltRun(conveyor, "Belt_Bridge",
            new Vector2(BridgeX, BeltSouthY), new Vector2(BridgeX, BeltNorthY), BeltWidth, BridgeOrder);

        // 육교를 받치는 기둥. 가늘어서 길을 막지 않고, 충돌도 없다.
        foreach (float t in new[] { 0.08f, 0.36f, 0.64f, 0.92f })
        {
            float y = Mathf.Lerp(BeltSouthY, BeltNorthY, t);
            CreateKegStationPiece(conveyor, "Bridge_Pillar", new Vector2(BridgeX - BeltWidth * 0.5f - 0.08f, y), new Vector2(0.16f, 0.5f), BeltRailColor, BridgeOrder + 3);
            CreateKegStationPiece(conveyor, "Bridge_Pillar", new Vector2(BridgeX + BeltWidth * 0.5f + 0.08f, y), new Vector2(0.16f, 0.5f), BeltRailColor, BridgeOrder + 3);
        }

        // 모서리 판: 벨트가 꺾이는 두 곳 (육교로 올라가고 내려오는 자리)
        CreateKegStationPiece(conveyor, "Corner_SouthWest", new Vector2(BridgeX, BeltSouthY), new Vector2(BeltWidth + 0.3f, BeltWidth + 0.3f), BeltPlateColor, BridgeOrder + 3);
        CreateKegStationPiece(conveyor, "Corner_NorthWest", new Vector2(BridgeX, BeltNorthY), new Vector2(BeltWidth + 0.3f, BeltWidth + 0.3f), BeltPlateColor, BridgeOrder + 3);

        BuildKegLift(conveyor);

        // 이동 연출이 쓰는 지점
        Transform path = new GameObject("Conveyor_Path").transform;
        path.SetParent(conveyor, false);
        builtSouthWestCorner = CreateMarker(path, "P1_SouthWestCorner", new Vector2(BridgeX, BeltSouthY));
        builtNorthWestCorner = CreateMarker(path, "P2_NorthWestCorner", new Vector2(BridgeX, BeltNorthY));
        builtLiftPoint = CreateMarker(path, "P3_LiftInside", new Vector2(KegLiftX, BeltNorthY));
    }

    /// <summary>
    /// 술통 승강기. 위쪽 벽에 붙은 작은 금속 상자이고, 입구(문)가 왼쪽 = 위쪽 벨트가 들어오는 쪽을 향한다.
    /// 위/오른쪽/아래는 벽으로 막혀 있고, 왼쪽에만 셔터 문이 있다. 술통 하나가 들어가는 크기라 사람은 탈 수 없다.
    /// </summary>
    private static void BuildKegLift(Transform parent)
    {
        float left = KegLiftX - KegLiftWidth * 0.5f;
        float right = KegLiftX + KegLiftWidth * 0.5f;
        float top = BreweryTop;
        float bottom = BreweryTop - KegLiftDepth;
        float centerY = (top + bottom) * 0.5f;
        const float Wall = 0.18f;

        // 충돌 전용 (보이지 않음): 승강기 전체를 막는다
        GameObject body = CreateQuadSprite("Keg_Lift");
        body.transform.SetParent(parent, false);
        body.transform.localPosition = new Vector3(KegLiftX, centerY, 0f);
        body.transform.localScale = new Vector3(KegLiftWidth, KegLiftDepth, 1f);
        body.GetComponent<SpriteRenderer>().color = new Color(0f, 0f, 0f, 0f);
        body.AddComponent<BoxCollider2D>().size = Vector2.one;

        Transform deco = new GameObject("Keg_Lift_Deco").transform;
        deco.SetParent(parent, false);

        // 안쪽 바닥(어두운 통로). 벨트(순서 0~2)보다 아래에 깔아서 벨트가 안으로 이어져 보이게 한다.
        CreateKegStationPiece(deco, "Shaft", new Vector2(KegLiftX, centerY), new Vector2(KegLiftWidth, KegLiftDepth), LiftDarkColor, BeltFloorOrder - 1);

        // 세 면의 벽 (위, 오른쪽, 아래). 술통(순서 2)보다 위에 그린다.
        CreateKegStationPiece(deco, "Wall_Top", new Vector2(KegLiftX, top - Wall * 0.5f), new Vector2(KegLiftWidth, Wall), LiftMetalColor, 4);
        CreateKegStationPiece(deco, "Wall_Right", new Vector2(right - Wall * 0.5f, centerY), new Vector2(Wall, KegLiftDepth), LiftMetalColor, 4);
        CreateKegStationPiece(deco, "Wall_Bottom", new Vector2(KegLiftX, bottom + Wall * 0.5f), new Vector2(KegLiftWidth, Wall), LiftMetalColor, 4);

        // 아래 벽의 노란/검정 경고 띠
        const int HazardCount = 6;
        float hazardWidth = KegLiftWidth / HazardCount;
        for (int i = 0; i < HazardCount; i++)
        {
            Color c = i % 2 == 0 ? new Color(0.95f, 0.78f, 0.15f) : new Color(0.10f, 0.10f, 0.10f);
            CreateKegStationPiece(deco, "Hazard", new Vector2(left + hazardWidth * (i + 0.5f), bottom + Wall * 0.5f), new Vector2(hazardWidth, Wall * 0.6f), c, 5);
        }

        // 입구(왼쪽): 벨트를 바라보는 셔터 문. 열릴 때 세로로 줄어든다 (KegDeliverySystem이 움직인다).
        float doorHeight = KegLiftDepth - Wall * 2f;
        builtLiftDoor = CreateKegStationPiece(deco, "Door", new Vector2(left + 0.09f, centerY), new Vector2(0.18f, doorHeight), LiftDoorColor, 5).transform;
        // 문틀 (입구 위아래의 짧은 기둥)
        CreateKegStationPiece(deco, "Frame_Top", new Vector2(left + 0.09f, top - Wall * 0.5f), new Vector2(0.3f, Wall), LiftMetalColor, 6);
        CreateKegStationPiece(deco, "Frame_Bottom", new Vector2(left + 0.09f, bottom + Wall * 0.5f), new Vector2(0.3f, Wall), LiftMetalColor, 6);

        // 표시등: 평소엔 어두운 빨강, 술통이 올라가는 동안 초록
        builtLiftLamp = CreateKegStationPiece(deco, "Lamp", new Vector2(right - 0.3f, top - Wall * 0.5f), new Vector2(0.3f, 0.12f), LampOffColor, 6).GetComponent<SpriteRenderer>();
    }

    // ═══════════════════════════════════════════════════════════
    //  펍: 벽 벨트 + 승강기 문 + 술통 선반 4칸
    // ═══════════════════════════════════════════════════════════

    // 좌표는 Pub_Interior 로컬. 북쪽 벽 정면은 y 12(바닥 선) ~ 17(천장)이고 술병 선반이 y 14.85 / 15.75에 있다.
    private const float PubKegBeltY = 12.95f;        // 벽 벨트 중심 높이. 벨트 위에 선 통의 윗면(14.65)이 술병 선반 밑(14.66)에 닿지 않는 높이
    private const float PubKegBeltWidth = 0.6f;
    private const float PubKegHatchX = 12f;          // 승강기 문 (계단 바로 왼쪽)
    private const float PubKegBeltLeftX = 2.8f;      // 벽 벨트 왼쪽 끝
    private const float PubKegShelfY = 11.5f;        // 술통 선반 판의 중심 높이 (바닥 위, 벽 바로 앞)
    private const float PubKegCenterY = 12.42f;      // 선반에 놓인 발효통의 중심 높이 (선반 윗면 11.72 위에 선다)
    private static readonly float[] PubKegSlotXs = { 10f, 8f, 6f, 4f }; // 0번 = 맨 오른쪽

    private const int PubKegWallOrder = -3;          // 벽 장식(-4) 위
    private const int PubKegShelfOrder = 2;          // 바닥 위, 술통(3)과 플레이어(5) 아래
    private const int PubKegOrder = 3;

    /// <summary>
    /// 펍 북쪽 벽(술병 선반 아래)에 술통 배송 설비를 만든다:
    ///  - 벽에 붙은 컨베이어 벨트 (오른쪽 → 왼쪽)와 그 오른쪽 끝의 승강기 문
    ///  - 벨트 바로 앞(아래)의 술통 선반 4칸. 오른쪽부터 1, 2, 3, 4번.
    /// </summary>
    private static void BuildPubKegStation(Transform pubInterior)
    {
        Transform station = new GameObject("Keg_Station").transform;
        station.SetParent(pubInterior, false);

        // ── 벽 벨트 ──
        builtPubBelt = CreateBeltRun(station, "Belt_Wall",
            new Vector2(PubKegHatchX, PubKegBeltY), new Vector2(PubKegBeltLeftX, PubKegBeltY), PubKegBeltWidth, PubKegWallOrder);
        // 벨트를 벽에 고정하는 받침대
        for (float x = PubKegBeltLeftX + 0.6f; x < PubKegHatchX - 0.8f; x += 2f)
            CreateKegStationPiece(station, "Belt_Bracket", new Vector2(x, PubKegBeltY - PubKegBeltWidth * 0.5f - 0.1f), new Vector2(0.14f, 0.2f), BeltRailColor, PubKegWallOrder);

        // ── 승강기 문 (벽에 난 작은 문. 술통 하나 크기) ──
        // 벨트 위에 선 발효통(폭 1.4, 높이 1.4)이 통째로 드나들 수 있는 크기
        const float HatchWidth = 1.7f;
        const float HatchHeight = 2.1f;
        float hatchCenterY = PubKegBeltY - PubKegBeltWidth * 0.5f + HatchHeight * 0.5f;
        CreateKegStationPiece(station, "Hatch_Frame", new Vector2(PubKegHatchX, hatchCenterY), new Vector2(HatchWidth + 0.24f, HatchHeight + 0.24f), LiftMetalColor, PubKegWallOrder);
        CreateKegStationPiece(station, "Hatch_Inside", new Vector2(PubKegHatchX, hatchCenterY), new Vector2(HatchWidth, HatchHeight), LiftDarkColor, PubKegWallOrder + 1);
        // 셔터 문: 술통(순서 3)보다 앞에 그려서 닫혀 있을 때 안을 가린다
        builtPubHatchDoor = CreateKegStationPiece(station, "Hatch_Door", new Vector2(PubKegHatchX, hatchCenterY), new Vector2(HatchWidth, HatchHeight), LiftDoorColor, PubKegOrder + 1).transform;
        builtPubHatchLamp = CreateKegStationPiece(station, "Hatch_Lamp", new Vector2(PubKegHatchX, hatchCenterY + HatchHeight * 0.5f + 0.24f), new Vector2(0.4f, 0.12f), LampOffColor, PubKegWallOrder + 1).GetComponent<SpriteRenderer>();
        builtPubHatchPoint = CreateMarker(station, "Hatch_Point", new Vector2(PubKegHatchX, PubKegBeltY + PubKegBeltWidth * 0.5f + TankVisual.FrontHeight * 0.5f)); // 벨트 윗면에 선 통의 중심

        // 기계 팔이 내려오기 시작하는 높이 (벽 맨 위. 벽 윗면에 가려져 있다가 내려온다)
        builtPubArmTop = CreateMarker(station, "Arm_Top", new Vector2(PubKegHatchX, PubRoomHalfHeight + PubWallFrontHeight));

        // ── 술통 선반 (벽 벨트 바로 앞) ──
        float shelfLeft = PubKegSlotXs[PubKegSlotXs.Length - 1] - 1.1f;
        float shelfRight = PubKegSlotXs[0] + 1.1f;
        float shelfMidX = (shelfLeft + shelfRight) * 0.5f;
        float shelfWidth = shelfRight - shelfLeft;
        Color shelfWood = new Color(0.40f, 0.26f, 0.14f);
        Color shelfDark = new Color(0.24f, 0.15f, 0.08f);

        CreateKegStationPiece(station, "Shelf_Front", new Vector2(shelfMidX, PubKegShelfY - 0.15f), new Vector2(shelfWidth, 0.5f), shelfDark, PubKegShelfOrder);
        CreateKegStationPiece(station, "Shelf_Top", new Vector2(shelfMidX, PubKegShelfY + 0.15f), new Vector2(shelfWidth, 0.14f), shelfWood, PubKegShelfOrder + 1);

        GameObject shelfObj = new GameObject("Bar_Keg_Shelf");
        shelfObj.transform.SetParent(station, false);
        BarKegShelf shelf = shelfObj.AddComponent<BarKegShelf>();

        Transform[] kegPoints = new Transform[PubKegSlotXs.Length];
        SpriteRenderer[] lamps = new SpriteRenderer[PubKegSlotXs.Length];
        for (int i = 0; i < PubKegSlotXs.Length; i++)
        {
            float x = PubKegSlotXs[i];

            // 자리: 상호작용(E)과 충돌을 담당. 선반 앞면 높이에 둔다.
            GameObject slot = new GameObject($"Keg_Slot_{i + 1}");
            slot.transform.SetParent(shelfObj.transform, false);
            slot.transform.localPosition = new Vector3(x, PubKegShelfY, 0f);
            slot.layer = LayerMask.NameToLayer("Interactable");
            BoxCollider2D col = slot.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.9f, 0.9f);
            slot.AddComponent<BarKegSlot>().Setup(shelf, i);

            kegPoints[i] = CreateMarker(slot.transform, "Keg_Point", new Vector2(0f, PubKegCenterY - PubKegShelfY));

            // 자리 구분 칸막이와 표시등
            CreateKegStationPiece(station, "Slot_Divider", new Vector2(x - 1f, PubKegShelfY + 0.3f), new Vector2(0.08f, 0.3f), shelfDark, PubKegShelfOrder + 1);
            lamps[i] = CreateKegStationPiece(station, "Slot_Lamp", new Vector2(x, PubKegShelfY - 0.15f), new Vector2(0.22f, 0.16f), new Color(0.20f, 0.20f, 0.22f), PubKegShelfOrder + 1).GetComponent<SpriteRenderer>();
        }
        CreateKegStationPiece(station, "Slot_Divider", new Vector2(shelfRight - 0.1f, PubKegShelfY + 0.3f), new Vector2(0.08f, 0.3f), shelfDark, PubKegShelfOrder + 1);

        shelf.Setup(kegPoints, lamps);
        builtKegShelf = shelf;
    }

    // ═══════════════════════════════════════════════════════════
    //  배송 시스템 (지하와 펍을 잇는다)
    // ═══════════════════════════════════════════════════════════

    private static void BuildKegDeliverySystem(Transform breweryRoot)
    {
        GameObject obj = new GameObject("Keg_Delivery_System");
        obj.transform.SetParent(breweryRoot, false);

        KegDeliverySystem system = obj.AddComponent<KegDeliverySystem>();
        system.SetupBrewery(builtSouthWestCorner, builtNorthWestCorner, builtLiftPoint,
            builtSouthBelt, builtBridgeBelt, builtNorthBelt, builtLiftDoor, builtLiftLamp);
        system.SetupPub(builtKegShelf, builtPubHatchPoint, builtPubHatchDoor, builtPubHatchLamp, builtPubBelt, builtPubArmTop);

        if (builtKegShelf == null)
            Debug.LogWarning("[TestSceneSetupTool] 펍의 술통 선반이 없어 배송 시스템을 연결하지 못했습니다. (BuildPubKegStation이 먼저 실행돼야 합니다)");
    }
}
