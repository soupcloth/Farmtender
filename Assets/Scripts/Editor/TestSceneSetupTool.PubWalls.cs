using UnityEngine;

// 펍 실내 벽 전용 생성 코드. TestSceneSetupTool.cs와 겹쳐 충돌하지 않게 partial 파일로 분리했다.
//
// 탑다운 3/4 시점의 벽 구성:
//  - 북쪽(위): 벽 정면(Wall_Front, 벽지)을 방 위쪽 바깥에 세우고, 그 위에 윗면(Wall_Top, 단면)을 얹는다.
//              술병 진열장(선반 아래 LED 띠 포함)은 이 정면에 건다.
//  - 남쪽(아래): 방 안쪽(펍 쪽)으로 올라오는 반투명 벽. 출구 문 앞은 열어 두고, 캐릭터가 비쳐 보인다.
//  - 동/서쪽(양옆): 윗면을 세로로 길게 이어 좌우 테두리를 막는다.
//  - 네 모서리: 벽은 끝까지 이어 두고, 걸을 수 있는 바닥의 네 모서리(±16, ±12)에 기둥을 세워 벽 이음새를 가린다.
//              기둥의 밑동이 바닥 모서리 좌표에 놓이고 위로 벽 높이만큼 솟는다(남쪽 기둥은 외벽/반투명 두 상태).
//
// 충돌/레이어 규칙
//  - Wall_Front: 보이기만 하고 충돌체 없음. 플레이어 뒤(낮은 Order)에 그려진다.
//  - Wall_Top: 충돌체는 여기에만 있고, Order가 플레이어(5)보다 높아서 캐릭터 머리가 벽 뒤로 가려진다.
//    북쪽은 정면 영역까지 막도록 충돌 박스를 정면 아래쪽까지 늘렸다(그래야 정면 위로 걸어 들어가지 못한다).
public static partial class TestSceneSetupTool
{
    // 방 안쪽 가장자리: x ±16, y ±12 (PubRoomHalfWidth/Height)
    private const float PubWallFrontHeight = 5f;     // 북쪽 벽 정면 높이 (높게)
    private const float PubWallTopThickness = 0.5f;  // 윗면(단면) 두께
    private const float PubSideWallVisual = 2.6f;    // 동/서쪽 벽 폭 (높은 벽으로 보이도록 두껍게)
    private const float PubSouthWallHeight = 3.5f;   // 남쪽 벽 높이(방 안쪽으로 올라오는 길이, 윗면 포함)
    private const float PubSouthDoorGap = 5f;        // 남쪽 벽에서 출구 문 앞을 비워 두는 폭
    private const float PubWallCollider = 2.6f;      // 남/동/서쪽 충돌 두께 (방 바깥쪽)
    private const float PubPillarWidth = 1.8f;       // 모서리 기둥 폭 (바닥 모서리를 중심으로 절반은 안쪽, 절반은 바깥쪽)

    private const int PubWallFrontOrder = -6;
    private const int PubWallDecorOrder = -4;
    private const int PubWallTopOrder = 8;           // 플레이어(5)보다 무조건 높게

    private static readonly Color PubWallPaper = new Color(0.42f, 0.22f, 0.20f);
    private static readonly Color PubWallStripe = new Color(0.36f, 0.18f, 0.17f);
    private static readonly Color PubWallWainscot = new Color(0.30f, 0.19f, 0.11f);
    private static readonly Color PubWallTrim = new Color(0.55f, 0.38f, 0.20f);
    private static readonly Color PubWallTopColor = new Color(0.50f, 0.34f, 0.20f);
    // 남쪽 벽은 반투명(이 값이 불투명도): 아래로 걸어도 캐릭터와 바닥이 비쳐 보인다
    private const float PubWallSouthAlpha = 0.45f;

    private static void BuildPubWalls(Transform pubInterior)
    {
        Transform walls = new GameObject("Walls").transform;
        walls.SetParent(pubInterior, false);

        float northBase = PubRoomHalfHeight;                       // 정면 아래(바닥과 닿는 선)
        float northFrontTop = northBase + PubWallFrontHeight;      // 정면 윗선
        float northTopCenter = northFrontTop + PubWallTopThickness * 0.5f;
        float northEdge = northFrontTop + PubWallTopThickness;     // 벽 맨 위
        float fullWidth = PubRoomHalfWidth * 2f + PubSideWallVisual * 2f;
        Color invisible = new Color(0f, 0f, 0f, 0f);

        // ── 북쪽: 정면(충돌 없음) + 윗면(충돌: 정면 영역까지 덮음). 양끝 이음새는 모서리 기둥이 가린다 ──
        BuildNorthWallFront(walls, northBase, northFrontTop);
        CreateWallTop(walls, "Wall_Top_North",
            new Vector2(0f, northTopCenter), new Vector2(fullWidth, PubWallTopThickness),
            new Vector2(0f, (northBase + northEdge) * 0.5f), new Vector2((PubRoomHalfWidth + PubWallCollider) * 2f, northEdge - northBase));

        // 북쪽 모서리 기둥: 바닥 모서리(±16, 12)에 밑동을 두고 북쪽 벽 맨 위까지 솟는다.
        // 북쪽 바닥 경계(y=12) 위는 이미 벽 충돌이라 기둥에 따로 충돌을 달 필요가 없다.
        float northPillarHeight = northEdge - northBase;
        BuildPillar(walls, "Pillar_NW", new Vector2(-PubRoomHalfWidth, northBase), PubPillarWidth, northPillarHeight, 1f);
        BuildPillar(walls, "Pillar_NE", new Vector2(PubRoomHalfWidth, northBase), PubPillarWidth, northPillarHeight, 1f);

        // ── 남쪽: 벽이 방 안쪽(펍 쪽)으로 올라오고 반투명. 정면(벽지) 구성은 북쪽과 같다 ──
        // 충돌은 바닥 경계 바깥쪽이라 걸을 수 있는 영역은 그대로이고, 벽은 위에 겹쳐 보이는 투명한 막이다.
        float southBase = -PubRoomHalfHeight;
        float southTop = southBase + PubSouthWallHeight;
        CreateWallTop(walls, "Wall_Top_South",
            new Vector2(0f, southBase - PubWallCollider * 0.5f), new Vector2(fullWidth, PubWallCollider),
            new Vector2(0f, southBase - PubWallCollider * 0.5f), new Vector2((PubRoomHalfWidth + PubWallCollider) * 2f, PubWallCollider),
            invisible);

        // 출구 문(Door_To_Farm, x=0) 앞은 벽을 열어 둔다: 왼쪽/오른쪽 두 조각
        float halfGap = PubSouthDoorGap * 0.5f;
        float segmentLength = fullWidth * 0.5f - halfGap;   // 문 개구부 가장자리 ~ 벽 바깥 끝
        float segmentCenter = halfGap + segmentLength * 0.5f;

        // 평소: 불투명한 펍 외벽 모양. 플레이어가 벽에 가려지면: 반투명 내부 벽 모양(PubWallFader가 전환한다)
        Transform southWall = new GameObject("South_Wall").transform;
        southWall.SetParent(walls, false);
        Transform exterior = new GameObject("Exterior").transform;
        exterior.SetParent(southWall, false);
        Transform interior = new GameObject("Interior").transform;
        interior.SetParent(southWall, false);

        foreach (float side in new[] { -1f, 1f })
        {
            string sideName = side < 0f ? "Left" : "Right";
            BuildSouthExteriorFace(exterior, "Exterior_" + sideName, new Vector2(side * segmentCenter, southBase), segmentLength, PubSouthWallHeight);
            AddWallBands(interior, "Interior_" + sideName, new Vector2(side * segmentCenter, southBase), segmentLength, PubSouthWallHeight,
                new Vector2(0f, -1f), PubWallSouthAlpha);
        }

        // 남쪽 모서리 기둥(SW/SE): 바닥 모서리(±16, -12)에 밑동을 둔다. 외벽 상태/반투명 상태 모두 만들어 남쪽 벽과 함께 전환한다.
        // 충돌은 외벽 쪽 기둥에만 달아서(밑동 0.8칸) 걸을 때 기둥 자리를 통과하지 못하게 한다.
        foreach (float side in new[] { -1f, 1f })
        {
            string cornerName = side < 0f ? "SW" : "SE";
            Vector2 pillarBase = new Vector2(side * PubRoomHalfWidth, southBase);
            BuildPillar(exterior, "Exterior_Pillar_" + cornerName, pillarBase, PubPillarWidth, PubSouthWallHeight, 1f, true);
            BuildPillar(interior, "Interior_Pillar_" + cornerName, pillarBase, PubPillarWidth, PubSouthWallHeight, PubWallSouthAlpha);
        }
        southWall.gameObject.AddComponent<PubWallFader>().Setup(exterior, interior);

        // ── 동/서쪽: 남쪽 벽 윗선에서 북쪽 맨 위까지 세로로 길게 ──
        // 보이는 모양은 남쪽 벽과 겹치지 않게 남쪽 벽 윗선에서 시작하고, 충돌은 남쪽 끝까지 이어진다.
        // 북쪽 벽과 만나는 이음새는 모서리 기둥이 가린다.
        float colBottom = southBase - PubWallCollider;
        float colCenterY = (colBottom + northEdge) * 0.5f;
        float colLength = northEdge - colBottom;
        float visCenterY = (southTop + northEdge) * 0.5f;
        float visLength = northEdge - southTop;

        CreateWallTop(walls, "Wall_Top_West",
            new Vector2(-PubRoomHalfWidth - PubSideWallVisual * 0.5f, visCenterY), new Vector2(PubSideWallVisual, visLength),
            new Vector2(-PubRoomHalfWidth - PubWallCollider * 0.5f, colCenterY), new Vector2(PubWallCollider, colLength),
            invisible);
        AddWallBands(walls, "Bands_West", new Vector2(-PubRoomHalfWidth, visCenterY), visLength, PubSideWallVisual,
            new Vector2(1f, 0f), 1f);

        CreateWallTop(walls, "Wall_Top_East",
            new Vector2(PubRoomHalfWidth + PubSideWallVisual * 0.5f, visCenterY), new Vector2(PubSideWallVisual, visLength),
            new Vector2(PubRoomHalfWidth + PubWallCollider * 0.5f, colCenterY), new Vector2(PubWallCollider, colLength),
            invisible);
        AddWallBands(walls, "Bands_East", new Vector2(PubRoomHalfWidth, visCenterY), visLength, PubSideWallVisual,
            new Vector2(-1f, 0f), 1f);
    }

    /// <summary>
    /// 남쪽 벽의 평소 모양: 펍 바깥 건물(Pub_Exterior)과 같은 어두운 나무색 외벽.
    /// 아래에서 위로 돌 기단 → 나무 판자(가로 줄) → 지붕 끝 순서이고, 모두 불투명이다.
    /// </summary>
    private static Transform BuildSouthExteriorFace(Transform parent, string name, Vector2 baseCenter, float length, float height)
    {
        const float Foundation = 0.5f;
        const float RoofEdge = 0.5f;

        Transform root = new GameObject(name).transform;
        root.SetParent(parent, false);

        int order = PubWallTopOrder + 1;
        float bodyBottom = Foundation;
        float bodyTop = height - RoofEdge;

        // 건물 몸통과 같은 색(펍 외부 Building_Visual의 나무색)
        CreateFrontPiece(root, "Foundation", baseCenter + new Vector2(0f, Foundation * 0.5f), new Vector2(length, Foundation), new Color(0.33f, 0.31f, 0.31f), order);
        CreateFrontPiece(root, "Body", baseCenter + new Vector2(0f, (bodyBottom + bodyTop) * 0.5f), new Vector2(length, bodyTop - bodyBottom), new Color(0.40f, 0.30f, 0.20f), order);
        CreateFrontPiece(root, "RoofEdge", baseCenter + new Vector2(0f, bodyTop + RoofEdge * 0.5f), new Vector2(length, RoofEdge), new Color(0.27f, 0.18f, 0.12f), order);

        // 판자 사이 가로 줄
        for (float y = bodyBottom + 0.85f; y < bodyTop - 0.1f; y += 0.85f)
            CreateFrontPiece(root, "Plank", baseCenter + new Vector2(0f, y), new Vector2(length, 0.07f), new Color(0.30f, 0.21f, 0.13f), order + 1);

        return root;
    }

    /// <summary>
    /// 남/동/서쪽 벽의 보이는 모양. 북쪽 벽과 같은 톤으로, 방 안쪽부터 바깥쪽 순서로 쌓는다:
    /// 징두리(나무 패널) → 장식선 → 벽지(세로 줄무늬) → 윗면(맨 바깥). 모두 플레이어보다 위에 그려진다.
    /// innerEdgeCenter는 벽이 방과 닿는 선의 가운데, inward는 벽에서 방 쪽으로 향하는 단위 벡터, alpha는 불투명도.
    /// 조각들이 서로 겹치지 않아서 반투명(남쪽 벽)이어도 겹친 부분이 진해지지 않는다.
    /// </summary>
    private static Transform AddWallBands(Transform parent, string name, Vector2 innerEdgeCenter, float length, float thickness, Vector2 inward, float alpha)
    {
        const float Wainscot = 0.6f;
        const float Trim = 0.12f;

        Transform root = new GameObject(name).transform;
        root.SetParent(parent, false);

        float paperStart = Wainscot + Trim;
        float capStart = thickness - PubWallTopThickness;
        bool verticalWall = Mathf.Abs(inward.x) > 0.5f; // 동/서쪽 벽은 세로로 길다
        Vector2 outward = -inward;
        Vector2 along = verticalWall ? Vector2.up : Vector2.right;

        // 안쪽 가장자리에서 t0~t1 만큼 떨어진 구간 전체를 덮는 띠
        void Band(string pieceName, float t0, float t1, Color color, int order)
        {
            Vector2 center = innerEdgeCenter + outward * ((t0 + t1) * 0.5f);
            Vector2 size = verticalWall ? new Vector2(t1 - t0, length) : new Vector2(length, t1 - t0);
            color.a = alpha;
            CreateFrontPiece(root, pieceName, center, size, color, order);
        }

        Band("Wainscot", 0f, Wainscot, PubWallWainscot, PubWallTopOrder + 1);
        Band("Trim", Wainscot, paperStart, PubWallTrim, PubWallTopOrder + 2);
        Band("Paper", paperStart, capStart, PubWallPaper, PubWallTopOrder + 1);
        Band("Cap", capStart, thickness, PubWallTopColor, PubWallTopOrder + 1);

        // 벽지 세로 줄무늬(북쪽 벽과 같은 간격). 반투명 벽에서는 겹쳐서 진해지므로 생략한다.
        if (alpha >= 0.99f)
        {
            float paperMid = (paperStart + capStart) * 0.5f;
            float paperThick = capStart - paperStart;
            for (float s = -length * 0.5f + 1f; s < length * 0.5f; s += 2f)
            {
                Vector2 center = innerEdgeCenter + outward * paperMid + along * s;
                Vector2 size = verticalWall ? new Vector2(paperThick, 0.7f) : new Vector2(0.7f, paperThick);
                CreateFrontPiece(root, "Stripe", center, size, PubWallStripe, PubWallTopOrder + 2);
            }
        }

        return root;
    }

    /// <summary>
    /// 벽 윗면 한 덩어리. 보이는 크기(visual)와 충돌 박스(collider)를 따로 지정한다
    /// (북쪽 벽은 윗면은 얇지만 충돌은 정면 아래까지 덮는다). 좌표는 Pub_Interior 기준 로컬.
    /// </summary>
    private static void CreateWallTop(Transform parent, string name, Vector2 visualCenter, Vector2 visualSize, Vector2 colliderCenter, Vector2 colliderSize, Color? colorOverride = null)
    {
        GameObject wall = CreateQuadSprite(name);
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = new Vector3(visualCenter.x, visualCenter.y, 0f);
        wall.transform.localScale = new Vector3(visualSize.x, visualSize.y, 1f);

        SpriteRenderer sr = wall.GetComponent<SpriteRenderer>();
        sr.color = colorOverride ?? PubWallTopColor;
        sr.sortingOrder = PubWallTopOrder;

        // 스케일이 곱해지므로 충돌 박스는 보이는 크기 기준 비율로 환산한다
        BoxCollider2D col = wall.AddComponent<BoxCollider2D>();
        col.size = new Vector2(colliderSize.x / visualSize.x, colliderSize.y / visualSize.y);
        col.offset = new Vector2((colliderCenter.x - visualCenter.x) / visualSize.x, (colliderCenter.y - visualCenter.y) / visualSize.y);
    }

    // ═══════════════════════════════════════════════════════════
    //  북쪽 벽 정면: 벽지 + 징두리 + 장식 (모두 충돌 없음)
    // ═══════════════════════════════════════════════════════════

    private static void BuildNorthWallFront(Transform walls, float baseY, float topY)
    {
        Transform front = new GameObject("Wall_Front_North").transform;
        front.SetParent(walls, false);

        float height = topY - baseY;
        float width = PubRoomHalfWidth * 2f + PubSideWallVisual * 2f; // 벽 끝까지 (양끝 이음새는 모서리 기둥이 가린다)

        // 벽지 바탕
        CreateFrontPiece(front, "Paper", new Vector2(0f, baseY + height * 0.5f), new Vector2(width, height), PubWallPaper, PubWallFrontOrder);

        // 세로 줄무늬 (2칸마다)
        for (float x = -PubRoomHalfWidth - 1f; x < PubRoomHalfWidth + PubSideWallVisual; x += 2f)
            CreateFrontPiece(front, "Stripe", new Vector2(x, baseY + height * 0.5f), new Vector2(0.7f, height), PubWallStripe, PubWallFrontOrder + 1);

        // 아래쪽 징두리(나무 패널)와 윗선 장식
        CreateFrontPiece(front, "Wainscot", new Vector2(0f, baseY + 0.45f), new Vector2(width, 0.9f), PubWallWainscot, PubWallFrontOrder + 2);
        CreateFrontPiece(front, "WainscotTrim", new Vector2(0f, baseY + 0.9f), new Vector2(width, 0.12f), PubWallTrim, PubWallFrontOrder + 3);

        // ── 술병 진열장: 바 뒤쪽(바 가로 부분 위, x 3~11) 벽에 선반 두 단 ──
        BuildBottleShelf(front, 3f, 11f, baseY + 1.5f);
        BuildBottleShelf(front, 3f, 11f, baseY + 2.4f);
        BuildBottleShelf(front, 3f, 11f, baseY + 3.3f);

    }

    /// <summary>
    /// 모서리 기둥. 아래부터 받침(플린스) → 기둥 몸통(왼쪽 밝고 오른쪽 어두운 세로 띠) → 주두(윗부분 장식) → 윗면 순서이다.
    /// 조각들이 서로 겹치지 않아서 반투명(alpha &lt; 1)이어도 겹친 부분이 진해지지 않는다.
    /// baseCenter는 기둥 바닥 가운데(바닥 모서리 좌표), width는 기둥 폭, height는 윗면까지 합친 전체 높이이다. 충돌은 벽은 Wall_Top_* 쪽에, 바닥에 서는 기둥은 withFootCollider로 밑동에만 둔다.
    /// </summary>
    private static Transform BuildPillar(Transform parent, string name, Vector2 baseCenter, float width, float height, float alpha, bool withFootCollider = false)
    {
        Transform root = new GameObject(name).transform;
        root.SetParent(parent, false);

        const int Order = PubWallTopOrder + 3;     // 플레이어와 벽 조각들보다 위 (벽 이음새를 확실히 가림)
        const float Plinth = 0.55f;
        const float PlinthTrim = 0.1f;
        const float Capital = 0.5f;
        const float CapitalTrim = 0.1f;
        float shaftWidth = width - 0.5f;
        float shaftBottom = Plinth + PlinthTrim;
        float shaftTop = height - PubWallTopThickness - Capital - CapitalTrim;
        float highlight = 0.3f;
        float shade = 0.35f;

        // y0~y1: 기둥 바닥에서의 높이, x0~x1: 기둥 왼쪽 끝에서의 거리
        void Piece(string pieceName, float x0, float x1, float y0, float y1, Color color, int order)
        {
            color.a = alpha;
            CreateFrontPiece(root, pieceName,
                new Vector2(baseCenter.x - width * 0.5f + (x0 + x1) * 0.5f, baseCenter.y + (y0 + y1) * 0.5f),
                new Vector2(x1 - x0, y1 - y0), color, order);
        }

        float shaftLeft = (width - shaftWidth) * 0.5f;
        Piece("Plinth", 0f, width, 0f, Plinth, new Color(0.30f, 0.27f, 0.26f), Order);
        Piece("PlinthTrim", 0.1f, width - 0.1f, Plinth, shaftBottom, PubWallTrim, Order);

        // 몸통: 왼쪽 하이라이트 / 가운데 / 오른쪽 그늘 (겹치지 않는 세 띠)
        Piece("ShaftLight", shaftLeft, shaftLeft + highlight, shaftBottom, shaftTop, new Color(0.46f, 0.31f, 0.18f), Order);
        Piece("ShaftMid", shaftLeft + highlight, shaftLeft + shaftWidth - shade, shaftBottom, shaftTop, new Color(0.34f, 0.21f, 0.12f), Order);
        Piece("ShaftShade", shaftLeft + shaftWidth - shade, shaftLeft + shaftWidth, shaftBottom, shaftTop, new Color(0.21f, 0.13f, 0.08f), Order);

        Piece("CapitalTrim", 0.1f, width - 0.1f, shaftTop, shaftTop + CapitalTrim, PubWallTrim, Order);
        Piece("Capital", 0f, width, shaftTop + CapitalTrim, shaftTop + CapitalTrim + Capital, new Color(0.26f, 0.17f, 0.10f), Order);
        Piece("Top", 0f, width, height - PubWallTopThickness, height, PubWallTopColor, Order);

        // 밑동 충돌: 바닥에 서는 기둥을 걸어서 통과하지 못하게 한다 (머리는 걸리지 않게 밑동 0.8칸만)
        if (withFootCollider)
        {
            const float FootDepth = 0.8f;
            GameObject foot = new GameObject("FootCollider");
            foot.transform.SetParent(root, false);
            foot.transform.position = new Vector3(baseCenter.x, baseCenter.y + FootDepth * 0.5f, 0f);
            BoxCollider2D col = foot.AddComponent<BoxCollider2D>();
            col.size = new Vector2(width, FootDepth);
        }

        return root;
    }

    private static void CreateFrontPiece(Transform parent, string name, Vector2 center, Vector2 size, Color color, int order)
    {
        GameObject piece = CreateQuadSprite(name);
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = new Vector3(center.x, center.y, 0f);
        piece.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = piece.GetComponent<SpriteRenderer>();
        sr.color = color;
        sr.sortingOrder = order; // 충돌체는 일부러 넣지 않는다
    }

    /// <summary>선반 한 단과 그 위에 놓인 술병들. shelfY는 선반 윗면 높이.</summary>
    private static void BuildBottleShelf(Transform parent, float xFrom, float xTo, float shelfY)
    {
        float length = xTo - xFrom;
        CreateFrontPiece(parent, "Shelf", new Vector2((xFrom + xTo) * 0.5f, shelfY - 0.06f), new Vector2(length, 0.12f), PubWallTrim, PubWallDecorOrder);
        // 선반 아래 LED 띠 (현대식 간접 조명 느낌)
        CreateFrontPiece(parent, "LedStrip", new Vector2((xFrom + xTo) * 0.5f, shelfY - 0.16f), new Vector2(length - 0.2f, 0.06f), new Color(1f, 0.93f, 0.74f), PubWallDecorOrder + 1);

        Color[] bottleColors =
        {
            new Color(0.80f, 0.55f, 0.15f), // 맥주
            new Color(0.55f, 0.12f, 0.25f), // 와인
            new Color(0.25f, 0.45f, 0.28f), // 녹색 병
            new Color(0.70f, 0.38f, 0.14f), // 위스키
            new Color(0.75f, 0.78f, 0.80f), // 투명 병
        };

        int index = 0;
        for (float x = xFrom + 0.4f; x <= xTo - 0.3f; x += 0.8f)
        {
            Color color = bottleColors[index % bottleColors.Length];
            float bodyHeight = 0.38f + 0.07f * (index % 3);   // 높이를 조금씩 다르게
            CreateFrontPiece(parent, "BottleBody", new Vector2(x, shelfY + bodyHeight * 0.5f), new Vector2(0.28f, bodyHeight), color, PubWallDecorOrder);
            CreateFrontPiece(parent, "BottleNeck", new Vector2(x, shelfY + bodyHeight + 0.1f), new Vector2(0.11f, 0.2f), color, PubWallDecorOrder);
            index++;
        }
    }
}
