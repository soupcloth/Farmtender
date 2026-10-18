using UnityEngine;

// 펍 실내의 바(카운터 + 의자) 전용 생성 코드. TestSceneSetupTool.cs와 겹쳐 충돌하지 않게 partial 파일로 분리했다.
public static partial class TestSceneSetupTool
{
    // 펍 실내 바닥은 32x24 (로컬 x -16~16, y -12~12). 아래 좌표는 모두 Pub_Interior 기준 로컬 좌표.
    private const float PubRoomHalfWidth = 16f;
    private const float PubRoomHalfHeight = 12f;

    // 지하 계단 (오른쪽 위, 세로로 긴 모양)
    private const float PubStairsX = 14f;
    private const float PubStairsWidth = 2f;
    private const float PubStairsHeight = 4.5f;
    private const float PubStairsY = PubRoomHalfHeight - 0.25f - PubStairsHeight * 0.5f; // 위쪽 벽에서 살짝 띄움
    // 계단 앞 스폰 위치: 계단 아래쪽 끝에서 1.5칸 아래
    private const float PubStairsSpawnY = PubStairsY - PubStairsHeight * 0.5f - 1.5f;

    // 바 카운터: 위쪽 벽에서 내려오는 세로 부분 + 거기서 오른쪽으로 꺾이는 가로 부분 (ㄴ자)
    private const float BarThickness = 2f;
    private const float BarVerticalX = 1f;          // 세로 부분 중심 x (x 0~2)
    private const float BarHorizontalY = 2f;        // 가로 부분 중심 y (y 1~3)
    private const float BarRightEndX = 12.3f;       // 가로 부분의 오른쪽 끝. 이 오른쪽(약 3.7칸)은 계단으로 가는 통로로 비워 둔다

    /// <summary>
    /// 펍 실내에 ㄴ자 바와 의자를 만든다. 바는 계단 반대쪽(계단은 오른쪽 위 구석)에 두고,
    /// 계단과 그 앞 통로는 막지 않는다.
    /// </summary>
    private static void BuildPubBar(Transform pubInterior)
    {
        Transform bar = new GameObject("Bar").transform;
        bar.SetParent(pubInterior, false);

        // 세로 부분: 위쪽 벽(y=12)에서 가로 부분 윗면(y=3)까지
        float verticalTop = PubRoomHalfHeight;
        float verticalBottom = BarHorizontalY + BarThickness * 0.5f;
        CreateBarBlock(bar, "Counter_Vertical",
            new Vector2(BarVerticalX, (verticalTop + verticalBottom) * 0.5f),
            new Vector2(BarThickness, verticalTop - verticalBottom));

        // 가로 부분: 세로 부분 왼쪽 끝(x=0)에서 오른쪽 끝까지
        float horizontalLeft = BarVerticalX - BarThickness * 0.5f;
        CreateBarBlock(bar, "Counter_Horizontal",
            new Vector2((horizontalLeft + BarRightEndX) * 0.5f, BarHorizontalY),
            new Vector2(BarRightEndX - horizontalLeft, BarThickness));

        // 눈에 보이는 입체 모양 (충돌 몸통 위에 얹는다)
        BuildBarVisuals(bar);

        // 펍 홀의 빈 바닥을 비추는 넓은 조명들 (ㄴ자 배치)
        BuildHallLights(bar);

        // 가장자리에 아주 약한 고정 색 조명 (핑크/보라/시안)
        BuildAccentLights(bar);

        // 현대식 펜던트 조명을 바를 따라 촘촘하게 단다
        BuildBarPendantLights(bar);

        // 의자: 세로 부분 왼쪽 5개, 가로 부분 아래 5개. ㄴ자 모서리 양쪽 자리는 비워 둔다 (모서리 의자는 서빙하기 불편하다, 사용자가 정함)
        Transform stools = new GameObject("Stools").transform;
        stools.SetParent(bar, false);

        float leftStoolX = horizontalLeft - 1.2f;
        for (int i = 0; i < BarStoolsPerSide; i++)
            CreateBarStool(stools, $"Stool_Left_{i + 1}", new Vector2(leftStoolX, LeftStoolY(i)));

        float bottomStoolY = BarHorizontalY - BarThickness * 0.5f - 1.2f;
        for (int i = 0; i < BarStoolsPerSide; i++)
            CreateBarStool(stools, $"Stool_Bottom_{i + 1}", new Vector2(BottomStoolX(i), bottomStoolY));

        // 의자마다 그 앞 바 윗면에 음식·술을 놓는 자리 (흰 네모 테두리). 손님이 앉아 있는 동안만 보인다 (PubCustomerManager)
        // 세로 부분 의자는 윗면 서쪽 가장자리 가까이, 가로 부분 의자는 윗면 앞 가장자리 가까이에 놓는다
        Transform spots = new GameObject("ServeSpots").transform;
        spots.SetParent(bar, false);
        float surfaceBottom = BarHorizontalY - BarThickness * 0.5f + 0.8f; // 윗면 시작 높이 (BuildBarVisuals와 같다)
        for (int i = 0; i < BarStoolsPerSide; i++)
            CreateServeSpot(spots, $"ServeSpot_Left_{i + 1}", new Vector2(horizontalLeft + 0.75f, LeftStoolY(i)));
        for (int i = 0; i < BarStoolsPerSide; i++)
            CreateServeSpot(spots, $"ServeSpot_Bottom_{i + 1}", new Vector2(BottomStoolX(i), surfaceBottom + 0.5f));
    }

    // 바 의자 자리: 세로 부분은 위에서부터 1.6칸 간격, 가로 부분은 모서리 다음 자리(예전 2번째 자리)부터 1.8칸 간격
    private const int BarStoolsPerSide = 5;
    private static float LeftStoolY(int i) { return 10.4f - 1.6f * i; }
    private static float BottomStoolX(int i) { return 1.4f + 1.8f * (i + 1); }

    private const float ServeSpotSize = 0.55f;

    private static void CreateServeSpot(Transform parent, string name, Vector2 position)
    {
        GameObject spot = new GameObject(name);
        spot.transform.SetParent(parent, false);
        spot.transform.localPosition = new Vector3(position.x, position.y, 0f);
        spot.transform.localScale = new Vector3(ServeSpotSize, ServeSpotSize, 1f);
        SpriteRenderer sr = spot.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateHollowSquareSprite();
        sr.color = new Color(0.92f, 0.9f, 0.86f, 0.9f); // 순수 흰색보다 살짝 누런 흰색 (그림 규칙)
        sr.sortingOrder = 4;                             // 바 윗면(2)과 결·모서리(3) 위
        // F/오른쪽 클릭으로 술을 내놓는 자리 (배율 0.55 안에서 1.6 = 약 0.9칸). 바 몸통과 겹치므로 트리거로 둔다
        spot.layer = LayerMask.NameToLayer("Interactable");
        BoxCollider2D col = spot.AddComponent<BoxCollider2D>();
        col.size = new Vector2(1.6f, 1.6f);
        col.isTrigger = true;
        spot.AddComponent<BarServeSpot>();
        spot.SetActive(false);
    }

    /// <summary>
    /// 충돌 전용 카운터 한 덩어리. 보이지 않고(알파 0) 걸을 수 있는 영역만 정한다.
    /// 눈에 보이는 모양은 BuildBarVisuals가 입체로 그린다.
    /// </summary>
    private static void CreateBarBlock(Transform parent, string name, Vector2 center, Vector2 size)
    {
        GameObject obj = CreateQuadSprite(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(center.x, center.y, 0f);
        obj.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
        sr.color = new Color(0f, 0f, 0f, 0f);
        sr.sortingOrder = 1;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = Vector2.one; // 스케일에 맞춰 자동 계산됨
    }

    /// <summary>
    /// ㄴ자 바의 입체 모양. 위에서 비스듬히 내려다보는 시점이라, 남쪽(화면 아래)을 향한 앞면이 보이고
    /// 윗면은 그 위에 놓인다. 서쪽/동쪽 끝에는 좁은 측면, 
    /// 좌표는 모두 Pub_Interior 기준 로컬 좌표(Bar 부모 스케일은 1).
    /// </summary>
    private static void BuildBarVisuals(Transform bar)
    {
        float left = BarVerticalX - BarThickness * 0.5f;      // 0
        float right = BarRightEndX;                           // 12.3
        float floorY = BarHorizontalY - BarThickness * 0.5f;  // 가로 부분 바닥(앞면 아랫선)
        float joinY = BarHorizontalY + BarThickness * 0.5f;   // 세로 부분이 이어지는 선
        float topY = PubRoomHalfHeight;                       // 세로 부분 위쪽 끝(벽에 닿음)
        const float FaceHeight = 0.8f;                        // 앞면(세로 면) 높이
        const float SideWidth = 0.3f;                         // 좁은 측면 폭
        float surfaceBottom = floorY + FaceHeight;            // 윗면 시작 높이
        float verticalRight = BarVerticalX + BarThickness * 0.5f;

        Color faceColor = new Color(0.30f, 0.18f, 0.10f);
        Color panelColor = new Color(0.36f, 0.22f, 0.13f);
        Color postColor = new Color(0.20f, 0.12f, 0.07f);
        Color sideColor = new Color(0.24f, 0.14f, 0.08f);
        Color topColor = new Color(0.14f, 0.08f, 0.05f);      // 윗면: 앞면/받침(0.20~0.36)보다 더 어둡게
        Color lipColor = new Color(0.22f, 0.14f, 0.08f);      // 모서리 하이라이트도 어두운 톤 안에서 살짝만 밝게
        Color grainColor = new Color(0.08f, 0.05f, 0.03f, 0.6f);

        void Piece(string pieceName, float x0, float x1, float y0, float y1, Color color, int order)
        {
            CreateFrontPiece(bar, pieceName, new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), new Vector2(x1 - x0, y1 - y0), color, order);
        }

        // ── 앞면: 세로 나무 패널 (기둥 + 들어간 판) + 하단 받침 ──
        Piece("Face", left, right, floorY, surfaceBottom, faceColor, 1);
        for (float x = left; x < right - 0.5f; x += 1.5f)
        {
            Piece("FacePost", x, x + 0.3f, floorY, surfaceBottom, postColor, 2);
            if (x + 1.5f <= right)
                Piece("FacePanel", x + 0.42f, x + 1.38f, floorY + 0.15f, surfaceBottom - 0.15f, panelColor, 2);
        }
        Piece("KickPlate", left, right, floorY, floorY + 0.12f, postColor, 3);

        // ── 좁은 측면 (서쪽: 세로 부분 왼쪽, 동쪽: 가로 부분 끝) ──
        Piece("Side_West", left, left + SideWidth, surfaceBottom, topY, sideColor, 1);
        Piece("Side_East", right - SideWidth, right, surfaceBottom, joinY, sideColor, 1);

        // ── 윗면: 세로 부분과 가로 부분이 이어진 ㄴ자 ──
        Piece("Top_Vertical", left + SideWidth, verticalRight, surfaceBottom, topY, topColor, 2);
        Piece("Top_Horizontal", left + SideWidth, right - SideWidth, surfaceBottom, joinY, topColor, 2);

        // 모서리 하이라이트(앞 가장자리, 서쪽 가장자리, 동쪽 끝)
        Piece("Lip_Front", left + SideWidth, right - SideWidth, surfaceBottom, surfaceBottom + 0.12f, lipColor, 3);
        Piece("Lip_West", left + SideWidth, left + SideWidth + 0.1f, surfaceBottom, topY, lipColor, 3);
        Piece("Lip_East", right - SideWidth - 0.1f, right - SideWidth, surfaceBottom, joinY, lipColor, 3);

        // 나뭇결 (윗면 위의 얇은 줄)
        for (int i = 1; i <= 3; i++)
            Piece("Grain_H" + i, left + 0.6f, right - 0.6f, surfaceBottom + 0.3f * i, surfaceBottom + 0.3f * i + 0.04f, grainColor, 3);
        foreach (float gx in new[] { 0.7f, 1.1f, 1.5f })
            Piece("Grain_V", gx, gx + 0.04f, joinY, topY - 0.3f, grainColor, 3);
    }

    // 홀 조명(바 주변 빈 바닥을 넓게 비추는 조명) 설정
    private const float HallLightIntensity = 0.3f;
    private const float HallLightRadius = 11f;
    // 따뜻한 골드/호박색 백열전구 톤 (차가운 남색 배경광을 중화한다)
    private static readonly Color HallLightColor = new Color(1f, 0.68f, 0.25f);

    // 바 안쪽(바텐더가 서는 자리)을 밝히는 큰 조명. 바 안쪽 공간은 x 2~16, y 3~12 (Pub_Interior 로컬 좌표).
    private const float BartenderLightIntensity = 0.55f;
    private const float BartenderLightRadius = 9f;
    private static readonly Vector2 BartenderLightPosition = new Vector2(7f, 7f);

    /// <summary>
    /// 펍 홀의 빈 바닥에 놓는 넓은 조명 5개. 보이는 물체는 없고 빛만 있다.
    /// ㄴ자 모양: 테이블(바) 왼쪽 빈 공간에 세로로 3개, 테이블 아래 빈 공간에 가로로 2개.
    /// 의자(x -1.2, y -0.2 이하)와 바 윗면을 피해 빈 바닥 한가운데에 둔다.
    /// </summary>
    private static void BuildHallLights(Transform bar)
    {
        Transform hall = new GameObject("Hall_Lights").transform;
        hall.SetParent(bar, false);

        // 왼쪽 빈 공간 (바 세로 부분 왼쪽, 의자 줄 x=-1.2보다 더 왼쪽): 위 → 아래
        Vector2[] leftColumn = { new Vector2(-8f, 8.5f), new Vector2(-8f, 4.5f), new Vector2(-8f, 0.5f) };
        // 테이블 아래 빈 공간 (바 가로 부분 아래, 의자 줄 y=-0.2보다 더 아래): 왼쪽 → 오른쪽
        Vector2[] belowRow = { new Vector2(-1f, -5.5f), new Vector2(7f, -5.5f) };

        for (int i = 0; i < leftColumn.Length; i++)
            CreateHallLight(hall, $"HallLight_Left_{i + 1}", leftColumn[i]);
        for (int i = 0; i < belowRow.Length; i++)
            CreateHallLight(hall, $"HallLight_Below_{i + 1}", belowRow[i]);

        CreateHallLight(hall, "Light_Bartender", BartenderLightPosition, BartenderLightIntensity, BartenderLightRadius);
    }

    private static void CreateHallLight(Transform parent, string name, Vector2 position,
        float intensity = HallLightIntensity, float radius = HallLightRadius)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(position.x, position.y, 0f);

        UnityEngine.Rendering.Universal.Light2D light = obj.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
        light.color = HallLightColor;
        light.intensity = intensity;
        light.pointLightOuterRadius = radius;
        light.pointLightInnerRadius = 1.5f;
        light.shadowsEnabled = false;
    }

    // 가장자리 은은한 색 조명 설정 (움직임 없이 고정)
    private const float AccentLightIntensity = 0.25f;
    private const float AccentLightRadius = 6.5f;
    private static readonly Color[] AccentColors =
    {
        new Color(1f, 0.25f, 0.7f),   // 핑크
        new Color(0.6f, 0.3f, 1f),    // 보라
        new Color(0.2f, 0.75f, 1f),   // 시안
    };

    /// <summary>
    /// 펍 가장자리(왼쪽 벽, 아래쪽, 오른쪽)에 놓는 아주 약한 색 조명 8개. 깜빡이거나 색이 변하지 않는다.
    /// 핑크 → 보라 → 시안 순으로 돌아가며 배정해 가장자리를 은은하게 물들인다.
    /// </summary>
    private static void BuildAccentLights(Transform bar)
    {
        Transform accents = new GameObject("Accent_Lights").transform;
        accents.SetParent(bar, false);

        Vector2[] positions =
        {
            new Vector2(-13f, 10f), new Vector2(-13f, 3f), new Vector2(-13f, -4f),
            new Vector2(-9f, -10f), new Vector2(0f, -10f), new Vector2(9f, -10f),
            new Vector2(14f, -4f), new Vector2(14f, 2f),
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject obj = new GameObject($"AccentLight_{i + 1}");
            obj.transform.SetParent(accents, false);
            obj.transform.localPosition = new Vector3(positions[i].x, positions[i].y, 0f);

            UnityEngine.Rendering.Universal.Light2D light = obj.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
            light.color = AccentColors[i % AccentColors.Length];
            light.intensity = AccentLightIntensity;
            light.pointLightOuterRadius = AccentLightRadius;
            light.pointLightInnerRadius = 1f;
            light.shadowsEnabled = false;
        }
    }

    // 펜던트 조명 설정
    private const float PendantSpacing = 1.6f;          // 세로 부분 조명 간격 (촘촘하게)
    private const int HorizontalPendantCount = 5;       // 가로 부분 조명 개수
    private const float PendantLightIntensity = 1.0f;
    private const float PendantLightRadius = 3.8f;
    // 아래(화면의 -y 방향)를 향하는 원뿔 조명. 갓이 위쪽과 옆을 가려서 빛이 테이블과 그 아래 주변에만 떨어진다.
    private const float PendantConeInnerAngle = 70f;    // 이 각도 안은 가장 밝음
    private const float PendantConeOuterAngle = 125f;   // 이 각도까지 서서히 약해짐
    // 2D 조명 원뿔은 오브젝트의 위쪽(+Y)을 향한다. 180도 돌려 아래를 향하게 한다. (방향이 반대로 보이면 0으로 바꾼다)
    private const float PendantAimRotationZ = 180f;

    /// <summary>
    /// 바를 따라 천장에서 늘어뜨린 현대식 펜던트 조명. 공중에 떠 보이지 않도록 세 가지를 함께 그린다:
    ///  1) 천장 레일: ㄴ자 바를 따라 이어진 어두운 금속 레일. 모든 줄이 이 레일에서 내려온다.
    ///  2) 줄과 고정판: 각 조명의 줄이 레일의 고정판까지 이어진다.
    ///  3) 카운터 위 빛 자국: 각 조명 바로 아래 카운터 윗면에 따뜻한 빛이 떨어진 자국을 깔아 조명과 바를 이어 준다.
    /// 조명은 플레이어보다 위에 그려지고, 그림자는 켜지 않는다(카운터 바로 위라 자기 그림자가 생기기 때문).
    /// </summary>
    private static void BuildBarPendantLights(Transform bar)
    {
        Transform lights = new GameObject("Pendant_Lights").transform;
        lights.SetParent(bar, false);

        float joinY = BarHorizontalY + BarThickness * 0.5f;
        const float RailThickness = 0.12f;
        Color railColor = new Color(0.10f, 0.10f, 0.12f);

        // 천장 레일 (가로: 카운터 위쪽 / 세로: 바 세로 부분 중심선을 따라)
        float horizontalRailY = BarHorizontalY + 2.8f;
        float railLeft = BarVerticalX;
        float railRight = BarRightEndX - 0.5f;
        float verticalRailTop = PubRoomHalfHeight - 0.2f;
        CreateFrontPiece(lights, "Rail_Horizontal",
            new Vector2((railLeft + railRight) * 0.5f, horizontalRailY),
            new Vector2(railRight - railLeft + RailThickness, RailThickness), railColor, 8);
        CreateFrontPiece(lights, "Rail_Vertical",
            new Vector2(BarVerticalX, (horizontalRailY + verticalRailTop) * 0.5f),
            new Vector2(RailThickness, verticalRailTop - horizontalRailY + RailThickness), railColor, 8);

        // 가로 부분: 카운터 중심선(y 2.4) 위쪽에 매달린 조명. 줄은 위의 가로 레일까지
        int index = 1;
        const float LampHeightAboveCounter = 1.2f;   // 조명이 카운터에서 떠 있는 높이(화면상 위쪽으로 밀려 보임)
        float counterMidY = BarHorizontalY + 0.4f;   // 윗면(y 1.8~3.0)의 가운데
        // 가로 부분: 카운터 길이에 걸쳐 같은 간격으로 HorizontalPendantCount개 (첫 조명 x=1.8, 마지막 x=BarRightEndX-0.9)
        float firstX = 1.8f;
        float lastX = BarRightEndX - 0.9f;
        for (int i = 0; i < HorizontalPendantCount; i++)
        {
            float x = HorizontalPendantCount > 1 ? Mathf.Lerp(firstX, lastX, i / (float)(HorizontalPendantCount - 1)) : firstX;
            Vector2 lamp = new Vector2(x, counterMidY + LampHeightAboveCounter);
            CreatePendantLight(lights, $"Pendant_{index++:00}", lamp, horizontalRailY - (lamp.y + 0.2f));
        }

        // 세로 부분: 위쪽 벽까지 같은 간격. 줄은 세로 레일에 닿는 짧은 길이
        for (float counterY = joinY + 1.4f; counterY + LampHeightAboveCounter <= PubRoomHalfHeight - 0.8f; counterY += PendantSpacing)
        {
            Vector2 lamp = new Vector2(BarVerticalX, counterY + LampHeightAboveCounter);
            CreatePendantLight(lights, $"Pendant_{index++:00}", lamp, 0.45f);
        }
    }

    /// <summary>
    /// 펜던트 조명 하나. cordLength는 갓 위쪽에서 레일까지의 줄 길이. 빛은 Light2D가 만들고, 타원형 장식(빛무리/빛 자국)은 그리지 않는다.
    /// </summary>
    private static void CreatePendantLight(Transform parent, string name, Vector2 position, float cordLength)
    {
        GameObject lamp = new GameObject(name);
        lamp.transform.SetParent(parent, false);
        lamp.transform.localPosition = new Vector3(position.x, position.y, 0f);

        const int Order = 9; // 천장에 매달린 조명: 플레이어(5)와 벽 윗면(8)보다 위

        // 줄: 갓 꼭대기에서 위의 레일까지
        float cordTop = 0.2f + cordLength;
        CreateFrontPiece(lamp.transform, "Cord", new Vector2(0f, (0.2f + cordTop) * 0.5f), new Vector2(0.04f, cordLength), new Color(0.08f, 0.08f, 0.09f), Order);
        // 레일의 고정판 (줄이 레일에 달려 있다는 것을 보여 준다)
        CreateFrontPiece(lamp.transform, "Canopy", new Vector2(0f, cordTop), new Vector2(0.22f, 0.09f), new Color(0.2f, 0.2f, 0.23f), Order);

        // 전구는 갓 안쪽에 숨긴다: 전구 위에 더 큰 갓을 덮어 빛의 광원이 직접 보이지 않게 한다
        GameObject bulb = CreateCircleSprite("Bulb");
        bulb.transform.SetParent(lamp.transform, false);
        bulb.transform.localPosition = new Vector3(0f, 0.0f, 0f);
        bulb.transform.localScale = new Vector3(0.26f, 0.14f, 1f);
        SpriteRenderer bulbSr = bulb.GetComponent<SpriteRenderer>();
        bulbSr.color = new Color(1f, 0.93f, 0.7f);
        bulbSr.sortingOrder = Order;

        // 어두운 금속 갓 (둥근 돔): 전구와 광원 위를 덮는다
        GameObject shade = CreateCircleSprite("Shade");
        shade.transform.SetParent(lamp.transform, false);
        shade.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        shade.transform.localScale = new Vector3(0.72f, 0.5f, 1f);
        SpriteRenderer shadeSr = shade.GetComponent<SpriteRenderer>();
        shadeSr.color = new Color(0.12f, 0.12f, 0.14f);
        shadeSr.sortingOrder = Order + 1;

        // 갓 아래 가장자리로 새어 나오는 얇은 빛 줄 (빛이 갓 아래로 나온다는 것만 암시)
        CreateFrontPiece(lamp.transform, "GlowRim", new Vector2(0f, -0.13f), new Vector2(0.44f, 0.05f), new Color(1f, 0.88f, 0.6f), Order + 2);

        // 실제 조명: 아래를 향하는 원뿔. 회전은 조명 전용 자식 오브젝트에만 줘서 스프라이트는 돌아가지 않게 한다
        GameObject lightObj = new GameObject("Light");
        lightObj.transform.SetParent(lamp.transform, false);
        lightObj.transform.localRotation = Quaternion.Euler(0f, 0f, PendantAimRotationZ);

        UnityEngine.Rendering.Universal.Light2D light = lightObj.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
        light.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
        light.color = new Color(1f, 0.85f, 0.6f);
        light.intensity = PendantLightIntensity;
        light.pointLightOuterRadius = PendantLightRadius;
        light.pointLightInnerRadius = 0f;                  // 광원 주변이 하얗게 뭉치지 않게
        light.pointLightInnerAngle = PendantConeInnerAngle;
        light.pointLightOuterAngle = PendantConeOuterAngle;
        light.shadowsEnabled = false;
    }

    /// <summary>바 의자: 어두운 받침 위에 붉은 방석. 작은 충돌이 있어 걸어 다닐 때 막히지만 의자 사이로는 지나갈 수 있다.</summary>
    private static void CreateBarStool(Transform parent, string name, Vector2 position)
    {
        GameObject stool = CreateCircleSprite(name);
        stool.transform.SetParent(parent, false);
        stool.transform.localPosition = new Vector3(position.x, position.y, 0f);
        stool.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
        SpriteRenderer baseSr = stool.GetComponent<SpriteRenderer>();
        baseSr.color = new Color(0.20f, 0.12f, 0.08f);
        baseSr.sortingOrder = 1;

        CircleCollider2D col = stool.AddComponent<CircleCollider2D>();
        col.radius = 0.5f; // 스케일 0.9 → 실제 반경 약 0.45

        GameObject seat = CreateCircleSprite("Seat");
        seat.transform.SetParent(stool.transform, false);
        seat.transform.localScale = new Vector3(0.72f, 0.72f, 1f);
        SpriteRenderer seatSr = seat.GetComponent<SpriteRenderer>();
        seatSr.color = new Color(0.62f, 0.18f, 0.16f);
        seatSr.sortingOrder = 2;
    }

    /// <summary>
    /// 지하 계단에 계단 느낌의 가로 줄무늬를 얹는다 (세로로 늘어난 계단이 단색 상자로만 보이지 않게).
    /// 부모의 스케일 때문에 자식 높이를 보정한다.
    /// </summary>
    private static void AddStairSteps(Transform stairs)
    {
        const int Steps = 6;
        float worldStepHeight = 0.12f;
        for (int i = 1; i < Steps; i++)
        {
            GameObject step = CreateQuadSprite($"Step_{i}");
            step.transform.SetParent(stairs, false);
            // 로컬 y: -0.5(아래) ~ 0.5(위)를 Steps 등분
            step.transform.localPosition = new Vector3(0f, -0.5f + i / (float)Steps, 0f);
            step.transform.localScale = new Vector3(0.9f, worldStepHeight / PubStairsHeight, 1f);
            SpriteRenderer sr = step.GetComponent<SpriteRenderer>();
            sr.color = new Color(0.32f, 0.30f, 0.34f);
            sr.sortingOrder = 2;
        }
    }
}
