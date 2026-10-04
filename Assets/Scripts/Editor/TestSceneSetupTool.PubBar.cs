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

        Color counterColor = new Color(0.36f, 0.22f, 0.12f);
        Color counterTopColor = new Color(0.55f, 0.36f, 0.20f);

        // 세로 부분: 위쪽 벽(y=12)에서 가로 부분 윗면(y=3)까지
        float verticalTop = PubRoomHalfHeight;
        float verticalBottom = BarHorizontalY + BarThickness * 0.5f;
        CreateBarBlock(bar, "Counter_Vertical",
            new Vector2(BarVerticalX, (verticalTop + verticalBottom) * 0.5f),
            new Vector2(BarThickness, verticalTop - verticalBottom), counterColor);

        // 가로 부분: 세로 부분 왼쪽 끝(x=0)에서 오른쪽 끝까지
        float horizontalLeft = BarVerticalX - BarThickness * 0.5f;
        CreateBarBlock(bar, "Counter_Horizontal",
            new Vector2((horizontalLeft + BarRightEndX) * 0.5f, BarHorizontalY),
            new Vector2(BarRightEndX - horizontalLeft, BarThickness), counterColor);

        // 윗면: 두 카운터를 가장자리에서 0.2칸 안쪽으로 덮되, 세로 윗면이 가로 부분 안쪽까지 내려와 모서리가 겹친다.
        // (같은 색 조각이 겹치므로 이음새 없이 하나로 이어진 ㄴ자 윗면이 된다)
        const float Inset = 0.2f;
        float horizontalBottom = BarHorizontalY - BarThickness * 0.5f;
        float verticalSurfaceTop = verticalTop - Inset;
        float verticalSurfaceBottom = horizontalBottom + Inset;
        CreateBarSurface(bar, "Surface_Vertical",
            new Vector2(BarVerticalX, (verticalSurfaceTop + verticalSurfaceBottom) * 0.5f),
            new Vector2(BarThickness - Inset * 2f, verticalSurfaceTop - verticalSurfaceBottom), counterTopColor);
        CreateBarSurface(bar, "Surface_Horizontal",
            new Vector2((horizontalLeft + Inset + BarRightEndX - Inset) * 0.5f, BarHorizontalY),
            new Vector2(BarRightEndX - horizontalLeft - Inset * 2f, BarThickness - Inset * 2f), counterTopColor);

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

    /// <summary>충돌이 있는 카운터 한 덩어리(몸통). 밝은 윗면은 CreateBarSurface로 따로 얹는다.</summary>
    private static void CreateBarBlock(Transform parent, string name, Vector2 center, Vector2 size, Color body)
    {
        GameObject obj = CreateQuadSprite(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = new Vector3(center.x, center.y, 0f);
        obj.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();
        sr.color = body;
        sr.sortingOrder = 1;

        BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
        col.size = Vector2.one; // 스케일에 맞춰 자동 계산됨

    }

    /// <summary>
    /// 카운터 윗면(밝은 면) 한 조각. 부모(Bar) 스케일이 1이라 월드 크기 그대로 지정한다.
    /// 두 카운터의 윗면 조각을 모서리에서 겹치게 놓아 하나로 이어진 ㄴ자 식탁으로 보이게 한다.
    /// </summary>
    private static void CreateBarSurface(Transform parent, string name, Vector2 center, Vector2 size, Color color)
    {
        GameObject surface = CreateQuadSprite(name);
        surface.transform.SetParent(parent, false);
        surface.transform.localPosition = new Vector3(center.x, center.y, 0f);
        surface.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = surface.GetComponent<SpriteRenderer>();
        sr.color = color;
        sr.sortingOrder = 2;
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
