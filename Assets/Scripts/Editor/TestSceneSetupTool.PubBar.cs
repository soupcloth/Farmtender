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

        // 의자: 세로 부분 왼쪽 6개, 가로 부분 아래 6개
        Transform stools = new GameObject("Stools").transform;
        stools.SetParent(bar, false);

        float leftStoolX = horizontalLeft - 1.2f;
        for (int i = 0; i < 6; i++)
            CreateBarStool(stools, $"Stool_Left_{i + 1}", new Vector2(leftStoolX, 10.4f - 1.6f * i));

        float bottomStoolY = BarHorizontalY - BarThickness * 0.5f - 1.2f;
        for (int i = 0; i < 6; i++)
            CreateBarStool(stools, $"Stool_Bottom_{i + 1}", new Vector2(1.4f + 1.8f * i, bottomStoolY));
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
    /// 윗면은 그 위에 놓인다. 서쪽/동쪽 끝에는 좁은 측면, 바닥에는 그림자를 깐다.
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
        Color topColor = new Color(0.60f, 0.40f, 0.22f);
        Color lipColor = new Color(0.76f, 0.56f, 0.34f);
        Color grainColor = new Color(0.50f, 0.32f, 0.17f, 0.55f);
        Color brass = new Color(0.78f, 0.60f, 0.25f);
        Color metal = new Color(0.62f, 0.64f, 0.68f);

        void Piece(string pieceName, float x0, float x1, float y0, float y1, Color color, int order)
        {
            CreateFrontPiece(bar, pieceName, new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), new Vector2(x1 - x0, y1 - y0), color, order);
        }

        // ── 바닥 그림자 (앞쪽과 서쪽) ──
        Piece("Shadow_Front", left - 0.4f, right + 0.5f, floorY - 0.9f, floorY, new Color(0f, 0f, 0f, 0.28f), -3);
        Piece("Shadow_West", left - 0.6f, left, floorY, topY, new Color(0f, 0f, 0f, 0.18f), -3);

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

        // ── 놋쇠 발걸이(바 앞 바닥 쪽, 충돌 없음) ──
        Piece("FootRail", left + 0.3f, right - 0.3f, floorY - 0.28f, floorY - 0.2f, brass, 2);
        for (float x = left + 0.9f; x < right - 0.5f; x += 3f)
            Piece("RailBracket", x, x + 0.1f, floorY - 0.28f, floorY, postColor, 2);

        // ── 윗면 소품: 맥주 탭 3개 ──
        Color[] handleColors = { new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.8f), new Color(0.9f, 0.7f, 0.2f) };
        for (int i = 0; i < 3; i++)
        {
            float x = 3.2f + 0.6f * i;
            Piece("TapTower", x - 0.07f, x + 0.07f, 2.10f, 2.60f, metal, 4);
            Piece("TapHead", x - 0.14f, x + 0.14f, 2.60f, 2.74f, metal, 4);
            Piece("TapHandle", x - 0.05f, x + 0.05f, 2.74f, 3.05f, handleColors[i], 4);
        }

        // ── 맥주잔 4개 (몸통 + 거품 + 손잡이) ──
        foreach (float mx in new[] { 6.6f, 7.6f, 9.2f, 10.4f })
        {
            Piece("MugBody", mx - 0.17f, mx + 0.17f, 2.05f, 2.45f, new Color(0.88f, 0.62f, 0.16f), 4);
            Piece("MugFoam", mx - 0.17f, mx + 0.17f, 2.45f, 2.57f, new Color(0.96f, 0.94f, 0.86f), 4);
            Piece("MugHandle", mx + 0.17f, mx + 0.29f, 2.15f, 2.38f, new Color(0.70f, 0.48f, 0.12f), 4);
        }

        // ── 병 하나 ──
        Piece("BottleBody", 11.18f, 11.42f, 2.05f, 2.50f, new Color(0.22f, 0.42f, 0.26f), 4);
        Piece("BottleNeck", 11.25f, 11.35f, 2.50f, 2.76f, new Color(0.22f, 0.42f, 0.26f), 4);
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
