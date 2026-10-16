using UnityEngine;

// 보행자 도보와 횡단보도.
// 도보: 각 도로의 양옆에 폭 1칸으로 맵 끝까지 깐다 (바닥 타일맵에 칠한다. 잔디가 아니라 경작할 수 없다).
// 횡단보도: 교차로의 네 갈래마다 정지선과 교차로 사이에 깐다 (흰 줄무늬). 펍 앞 도보가 주차장 입구·출구 통로를 지나는 곳에도 깐다.
// 나중에 NPC가 걸어 다닐 길이 되므로, 도보와 횡단보도의 자리는 여기 한 곳에서 정한다.
public static partial class TestSceneSetupTool
{
    private const int SidewalkOffset = 3;          // 도로 중심 칸(0)에서 도보 칸까지 (도로는 -2 ~ 2칸, 도보는 -3칸과 +3칸)
    private const float CrosswalkWidth = 1.5f;     // 횡단보도의 폭 (차가 지나가는 방향으로의 길이)
    private const float CrosswalkStripe = 0.3f;    // 줄무늬 한 줄의 두께
    private const float CrosswalkSpacing = 0.65f;  // 줄무늬 사이 간격 (줄 중심에서 다음 줄 중심까지)
    private static readonly Color SidewalkColor = new Color(0.74f, 0.72f, 0.68f);

    /// <summary>
    /// 이 칸이 도보인지 (도로 칸이 아닐 때만 부른다). 세로 도로의 좌우 열, 가로 도로의 위아래 줄, 그리고 펍 정문 앞으로 이어지는 길.
    /// </summary>
    private static bool IsSidewalkTile(int x, int y)
    {
        if (x == -SidewalkOffset || x == SidewalkOffset) return true;
        if (y == -SidewalkOffset || y == SidewalkOffset) return true;

        // 펍 정문(건물 아래쪽 가운데, 폭 3칸) 앞: 도로 옆 도보에서 문까지 한 줄
        int doorLeft = Mathf.FloorToInt(PubExteriorX) - 2, doorRight = Mathf.FloorToInt(PubExteriorX) + 1;
        return y == SidewalkOffset + 1 && x >= doorLeft && x <= doorRight;
    }

    private static UnityEngine.Tilemaps.Tile GetSidewalkTile()
    {
        return GetOrCreateTile("SidewalkTile", SidewalkColor);
    }

    /// <summary>
    /// 교차로 네 갈래의 횡단보도와 펍 주차장 입구·출구 통로의 횡단보도를 만든다.
    /// 교차로 횡단보도는 정지선(도로 지도의 stopDistance)과 교차로 사이, 도보 줄 바로 바깥에 놓는다.
    /// </summary>
    private static void BuildCrosswalks(Transform parent)
    {
        Transform root = new GameObject("Crosswalks").transform;
        root.SetParent(parent, false);

        const float center = 0.5f;      // 교차로 중심 (RoadCenter)
        const float roadHalf = 2.5f;    // 도로 폭의 절반
        float stop = new RoadGraphBuilder().stopDistance;
        // 교차로 쪽 끝은 도보 칸 바깥 선, 정지선 쪽 끝은 정지선(두께 0.4)에서 0.3칸 앞
        float inner = roadHalf + 1f;
        float outer = Mathf.Min(stop - 0.5f, inner + CrosswalkWidth);
        float mid = (inner + outer) * 0.5f;
        float depth = outer - inner;

        // 사람은 도로를 가로질러 건넌다. 줄무늬는 차가 달리는 방향으로 길고, 건너는 방향으로 늘어선다
        CreateCrosswalk(root, "Crosswalk_West", new Vector2(center - mid, center), depth, 2f * roadHalf, false);
        CreateCrosswalk(root, "Crosswalk_East", new Vector2(center + mid, center), depth, 2f * roadHalf, false);
        CreateCrosswalk(root, "Crosswalk_North", new Vector2(center, center + mid), depth, 2f * roadHalf, true);
        CreateCrosswalk(root, "Crosswalk_South", new Vector2(center, center - mid), depth, 2f * roadHalf, true);

        // 펍 앞 도보(가로 도로 위쪽 도보 줄)가 주차장 입구·출구 통로를 지나는 곳. 차는 위아래로 지나가고 사람은 옆으로 건넌다
        float sidewalkY = SidewalkOffset + 0.5f;
        const float corridorWidth = 3f;
        CreateCrosswalk(root, "Crosswalk_PubEntrance", new Vector2(PubExteriorX + PubLotEnterOffsetX, sidewalkY), 1f, corridorWidth, true);
        CreateCrosswalk(root, "Crosswalk_PubExit", new Vector2(PubExteriorX - PubLotEnterOffsetX, sidewalkY), 1f, corridorWidth, true);
    }

    /// <summary>
    /// 횡단보도 하나. depth = 차가 지나가는 방향으로의 길이, span = 사람이 건너는 거리.
    /// carsVertical이면 차가 위아래로 지나가는 길(사람은 좌우로 건넌다), 아니면 차가 좌우로 지나가는 길.
    /// </summary>
    private static void CreateCrosswalk(Transform parent, string name, Vector2 center, float depth, float span, bool carsVertical)
    {
        Transform walk = new GameObject(name).transform;
        walk.SetParent(parent, false);
        walk.position = center;

        // 줄무늬는 사람이 건너는 방향으로 늘어선다. 가운데로 모아 양 끝에 여유를 둔다
        int count = Mathf.Max(1, Mathf.FloorToInt((span - CrosswalkStripe) / CrosswalkSpacing) + 1);
        float first = -(count - 1) * CrosswalkSpacing * 0.5f;
        for (int i = 0; i < count; i++)
        {
            float along = first + i * CrosswalkSpacing;
            GameObject stripe = new GameObject("Stripe_" + i);
            stripe.transform.SetParent(walk, false);
            stripe.transform.localPosition = carsVertical ? new Vector3(along, 0f, 0f) : new Vector3(0f, along, 0f);
            stripe.transform.localScale = carsVertical ? new Vector3(CrosswalkStripe, depth, 1f) : new Vector3(depth, CrosswalkStripe, 1f);

            SpriteRenderer sr = stripe.AddComponent<SpriteRenderer>();
            sr.sprite = GetOrCreateSquareSprite();
            sr.color = Color.white;
            sr.sortingOrder = 1; // 정지선과 같은 높이: 도로 위, 차 아래
        }
    }
}
