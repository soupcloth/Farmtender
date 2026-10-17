using UnityEngine;

// 보행자 도보와 횡단보도.
// 도보: 각 도로의 양옆에 폭 3칸으로 맵 끝까지 깐다 (바닥 타일맵에 칠한다. 잔디가 아니라 경작할 수 없다).
// 횡단보도: 교차로의 네 갈래마다 정지선과 교차로 사이에 깐다 (흰 줄무늬, 도보 줄과 같은 폭).
// 펍 주차장 입구·출구 통로는 도보를 끊고 차가 다니는 바닥으로 두고, 도보가 지나가는 자리에 횡단보도 줄만 긋는다.
// 나중에 NPC가 걸어 다닐 길이 되므로, 도보와 횡단보도의 자리는 여기 한 곳에서 정한다.
public static partial class TestSceneSetupTool
{
    private const int SidewalkOffset = 3;          // 도로 중심 칸(0)에서 도보가 시작하는 칸 (도로는 -2 ~ 2칸)
    private const int SidewalkWidth = 3;           // 도보 폭 (칸). 도보는 3 ~ 5칸과 -3 ~ -5칸
    private const float PubCorridorHalfWidth = 1.5f; // 펍 주차장 입구·출구 통로의 반폭 (도보를 끊는 폭)
    private const float CrosswalkStripe = 0.3f;    // 줄무늬 한 줄의 두께
    private const float CrosswalkSpacing = 0.65f;  // 줄무늬 사이 간격 (줄 중심에서 다음 줄 중심까지)
    private static readonly Color SidewalkColor = new Color(0.74f, 0.72f, 0.68f);

    /// <summary>
    /// 이 칸이 도보인지 (도로 칸이 아닐 때만 부른다). 세로 도로의 좌우 열, 가로 도로의 위아래 줄, 그리고 펍 정문 앞으로 이어지는 길.
    /// </summary>
    private static bool IsSidewalkTile(int x, int y)
    {
        bool column = InBand(x), row = InBand(y);
        if (!column && !row) return false;

        // 펍 주차장 입구·출구 통로가 위쪽 도보를 지나는 곳은 차가 다니는 바닥으로 둔다 (횡단보도 줄만 긋는다)
        if (row && y > 0 && !column)
        {
            float cx = x + 0.5f;
            if (Mathf.Abs(cx - (PubExteriorX + PubLotEnterOffsetX)) < PubCorridorHalfWidth) return false;
            if (Mathf.Abs(cx - (PubExteriorX - PubLotEnterOffsetX)) < PubCorridorHalfWidth) return false;
        }
        return true;
    }

    // 도로 옆 도보 띠 안의 칸인지 (도로 중심 칸에서 SidewalkOffset ~ SidewalkOffset + SidewalkWidth - 1칸)
    private static bool InBand(int v)
    {
        int d = Mathf.Abs(v);
        return d >= SidewalkOffset && d < SidewalkOffset + SidewalkWidth;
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
        // 건너는 도보 띠(교차로 중심에서 2.5 ~ 5.5칸)와 같은 자리. 정지선(두께 0.4) 쪽 끝은 정지선에 닿지 않게 조금 앞에서 끝낸다
        float inner = roadHalf;
        float outer = Mathf.Min(stop - 0.25f, roadHalf + SidewalkWidth);
        float mid = (inner + outer) * 0.5f;
        float depth = outer - inner;

        // 사람은 도로를 가로질러 건넌다. 줄무늬는 차가 달리는 방향으로 길고, 건너는 방향으로 늘어선다
        CreateCrosswalk(root, "Crosswalk_West", new Vector2(center - mid, center), depth, 2f * roadHalf, false);
        CreateCrosswalk(root, "Crosswalk_East", new Vector2(center + mid, center), depth, 2f * roadHalf, false);
        CreateCrosswalk(root, "Crosswalk_North", new Vector2(center, center + mid), depth, 2f * roadHalf, true);
        CreateCrosswalk(root, "Crosswalk_South", new Vector2(center, center - mid), depth, 2f * roadHalf, true);

        // 펍 앞 도보(가로 도로 위쪽 도보 띠)가 주차장 입구·출구 통로를 지나는 곳. 차는 위아래로 지나가고 사람은 옆으로 건넌다
        float bandMid = SidewalkOffset + SidewalkWidth * 0.5f;
        CreateCrosswalk(root, "Crosswalk_PubEntrance", new Vector2(PubExteriorX + PubLotEnterOffsetX, bandMid), SidewalkWidth, PubCorridorHalfWidth * 2f, true);
        CreateCrosswalk(root, "Crosswalk_PubExit", new Vector2(PubExteriorX - PubLotEnterOffsetX, bandMid), SidewalkWidth, PubCorridorHalfWidth * 2f, true);

        // 주차장에서 나오는 차가 서는 출구 정지선 (횡단보도 바로 위. 차는 이 선의 위쪽 끝에 앞 범퍼를 맞춰 선다)
        GameObject line = new GameObject("StopLine_PubExit_Line");
        line.transform.SetParent(root, false);
        line.transform.position = new Vector2(PubExteriorX - PubLotEnterOffsetX, PubParkingManager.ExitStopLineY - 0.2f);
        line.transform.localScale = new Vector3(PubCorridorHalfWidth * 2f, 0.4f, 1f);
        SpriteRenderer lineSr = line.AddComponent<SpriteRenderer>();
        lineSr.sprite = GetOrCreateSquareSprite();
        lineSr.color = Color.white;
        lineSr.sortingOrder = 1;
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

public static partial class TestSceneSetupTool
{
    /// <summary>
    /// 보행 지도(Walk_Graph)와 행인 생성기를 만든다. 도보 가운데 줄, 횡단보도(교차로·펍 주차장 통로), 맵 끝, 펍 정문 길.
    /// 씬 화면에서 Walk_Graph 오브젝트의 기즈모로 볼 수 있다.
    /// </summary>
    private static void BuildWalkGraph(Transform parent)
    {
        GameObject obj = new GameObject("Walk_Graph");
        obj.transform.SetParent(parent);
        WalkGraph graph = obj.AddComponent<WalkGraph>();

        const float center = 0.5f;                                  // 도로 중심선 (RoadCenter)
        float lineOffset = SidewalkOffset - 0.5f + SidewalkWidth * 0.5f; // 도로 중심선에서 도보 띠 가운데까지 (4칸)
        WalkGraphBuilder builder = new WalkGraphBuilder { sidewalkOffset = lineOffset, roadHalfWidth = 2.5f };
        builder.AddRoad(new Vector2(center, -RoadEnd), new Vector2(center, RoadEnd));
        builder.AddRoad(new Vector2(-RoadEnd, center), new Vector2(RoadEnd, center));

        // 펍 앞 도보가 주차장 입구·출구 통로를 지나는 곳 (차가 지나가는 자리라 횡단보도로 다룬다)
        float frontY = center + lineOffset;
        builder.AddCrosswalk(new Vector2(PubExteriorX + PubLotEnterOffsetX, frontY), PubCorridorHalfWidth);
        builder.AddCrosswalk(new Vector2(PubExteriorX - PubLotEnterOffsetX, frontY), PubCorridorHalfWidth);

        // 펍 정문: 건물 아래쪽(도보 바로 위) 가운데
        builder.AddPubDoor(new Vector2(PubExteriorX, frontY), new Vector2(PubExteriorX, SidewalkOffset + SidewalkWidth - 0.2f));
        builder.BuildInto(graph);
        graph.crosswalkHalfWidth = 1.4f; // 교차로 횡단보도 폭(2.8)의 절반

        Debug.Log($"보행 지도를 만들었습니다. 점 {graph.nodes.Count}개, 선 {graph.edges.Count}개, 맵 끝 {graph.NodesOfKind(WalkNodeKind.End).Count}곳");

        PedestrianSpawner spawner = obj.AddComponent<PedestrianSpawner>();
        UnityEditor.SerializedObject so = new UnityEditor.SerializedObject(spawner);
        so.FindProperty("bodySprite").objectReferenceValue = GetOrCreateSquareSprite();
        SetPersonArts(so.FindProperty("personArts"));
        so.ApplyModifiedProperties();
    }
}
