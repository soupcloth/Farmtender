using UnityEditor;
using UnityEngine;

// 도로 지도(RoadGraph) 생성 코드. 차가 따라갈 차선과 교차로 연결을 도로 배치로부터 만든다.
// 맵을 넓힐 때는 여기에 AddRoad만 추가하면 된다 (교차로와 회전 길은 알아서 만들어진다).
public static partial class TestSceneSetupTool
{
    // 도로 배치: 중심선이 (0.5, 0.5)에서 만나는 세로·가로 도로. 폭 5칸(차선 2개), 맵 끝(±40)까지.
    private const float RoadCenter = 0.5f;
    private const float RoadEnd = 40f;

    /// <summary>
    /// 도로 지도를 만들어 씬에 넣는다. 만든 뒤 지도가 제대로 이어졌는지 확인해 콘솔에 적는다.
    /// 씬 화면에서 Road_Graph 오브젝트의 기즈모로 차선과 지점을 볼 수 있다.
    /// </summary>
    private static void BuildRoadGraph(Transform parent)
    {
        GameObject graphObj = new GameObject("Road_Graph");
        graphObj.transform.SetParent(parent);
        graphObj.transform.position = Vector3.zero;
        RoadGraph graph = graphObj.AddComponent<RoadGraph>();

        RoadGraphBuilder builder = new RoadGraphBuilder();
        builder.AddRoad(new Vector2(RoadCenter, -RoadEnd), new Vector2(RoadCenter, RoadEnd));  // 세로 도로 (남 → 북)
        builder.AddRoad(new Vector2(-RoadEnd, RoadCenter), new Vector2(RoadEnd, RoadCenter));  // 가로 도로 (서 → 동)

        // 펍 주차장으로 드나드는 자리 (가로 도로의 서쪽 구간). 주차장 안쪽 길은 아직 지도에 넣지 않았다
        PubParkingManager parking = Object.FindAnyObjectByType<PubParkingManager>();
        if (parking != null && parking.entranceNode != null && parking.exitNode != null)
        {
            builder.AddAccess(new Vector2(parking.entranceNode.position.x, RoadCenter), RoadAccessKind.PubEntrance);
            builder.AddAccess(new Vector2(parking.exitNode.position.x, RoadCenter), RoadAccessKind.PubExit);
        }
        else
        {
            Debug.LogWarning("도로 지도: 펍 주차장을 찾지 못해 드나드는 자리를 넣지 못했습니다.");
        }

        builder.BuildInto(graph);

        string report;
        if (graph.Validate(out report)) Debug.Log("도로 지도를 만들었습니다. " + report);
        else Debug.LogError("도로 지도에 문제가 있습니다. " + report);

        BuildRoadCarSpawner(parent, graphObj);
    }

    /// <summary>
    /// 차의 원본(꺼 둔 상태)과 차 생성기를 만든다. 생성기는 도로 지도의 진입 지점마다 차를 만들어 목적지로 보낸다.
    /// </summary>
    private static void BuildRoadCarSpawner(Transform parent, GameObject graphObj)
    {
        GameObject template = new GameObject("RoadCar_Prefab");
        template.transform.SetParent(parent);
        template.SetActive(false);

        SpriteRenderer sr = template.AddComponent<SpriteRenderer>();
        sr.sprite = GetOrCreateSquareSprite();
        sr.color = new Color(0.2f, 0.4f, 0.8f); // 파란색 차
        sr.sortingOrder = 5;
        template.transform.localScale = new Vector3(1.5f, 2.5f, 1f); // 폭 1.5, 길이 2.5

        BoxCollider2D col = template.AddComponent<BoxCollider2D>();
        col.size = new Vector2(1f, 1f);

        Rigidbody2D rb = template.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        template.AddComponent<RoadCar>();

        RoadCarSpawner spawner = graphObj.AddComponent<RoadCarSpawner>();
        SerializedObject so = new SerializedObject(spawner);
        so.FindProperty("carPrefab").objectReferenceValue = template;
        so.ApplyModifiedProperties();
    }
}
