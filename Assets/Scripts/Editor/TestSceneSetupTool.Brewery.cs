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

    /// <summary>
    /// 양조통(탱크)을 양조장 위쪽 벽과 아래쪽 벽을 따라 벽에서 벽까지 가득 채운다.
    /// 계단(Stairs_To_Pub)이 있는 칸만 비워 둔다.
    /// </summary>
    private static void BuildBreweryTanks(Transform breweryRoot, Vector2 stairsLocalCenter, Vector2 stairsSize)
    {
        Transform tanks = new GameObject("Brew_Tanks").transform;
        tanks.SetParent(breweryRoot, false);

        int count = Mathf.RoundToInt(BreweryHalfWidth * 2f / TankWidth);
        float rowY = BreweryHalfHeight - TankDepth * 0.5f;

        for (int row = 0; row < 2; row++)
        {
            bool isTopRow = row == 0;
            float y = isTopRow ? rowY : -rowY;

            for (int i = 0; i < count; i++)
            {
                float x = -BreweryHalfWidth + TankWidth * (i + 0.5f);

                // 계단과 겹치는 칸은 비워서 계단이 막히지 않게 한다
                if (OverlapsStairs(x, y, stairsLocalCenter, stairsSize)) continue;

                string rowName = isTopRow ? "Top" : "Bottom";
                CreateBrewTank(tanks, $"Tank_{rowName}_{i + 1:00}", new Vector3(x, y, 0f), isTopRow);
            }
        }
    }

    private static bool OverlapsStairs(float x, float y, Vector2 stairsCenter, Vector2 stairsSize)
    {
        float halfW = TankWidth * 0.5f + stairsSize.x * 0.5f;
        float halfH = TankDepth * 0.5f + stairsSize.y * 0.5f;
        return Mathf.Abs(x - stairsCenter.x) < halfW && Mathf.Abs(y - stairsCenter.y) < halfH;
    }

    /// <summary>
    /// 구리빛 양조통 하나. 몸통(충돌 있음) + 벽 쪽 어두운 띠 + 하이라이트 + 방 쪽 밸브.
    /// 나중에 양조 기능(IInteractable 등)을 붙일 수 있도록 몸통 오브젝트 하나가 루트다.
    /// </summary>
    private static void CreateBrewTank(Transform parent, string name, Vector3 localPos, bool isTopRow)
    {
        // 방 안쪽을 향하는 방향: 위쪽 줄은 아래(-1), 아래쪽 줄은 위(+1)
        float toRoom = isTopRow ? -1f : 1f;

        GameObject body = CreateQuadSprite(name);
        body.transform.SetParent(parent, false);
        body.transform.localPosition = localPos;
        body.transform.localScale = new Vector3(TankWidth - TankGap, TankDepth, 1f);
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
}
