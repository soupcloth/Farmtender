using System.Collections.Generic;
using UnityEngine;

// 도로 지도를 씬 화면에 그린다 (기즈모를 켜면 게임 화면에서도 보인다).
// 차선은 진행 방향 화살표와 함께, 지점은 종류별 색으로 그린다.
public partial class RoadGraph
{
    [Header("Debug Drawing")]
    [Tooltip("씬 화면에 차선과 지점을 그린다")]
    public bool drawGizmos = true;
    [Tooltip("차선과 지점의 번호를 글자로 적는다 (씬 화면에서만 보인다)")]
    public bool drawLabels = true;

    private static readonly Color RoadLaneColor = new Color(0.25f, 0.85f, 1f, 0.9f);       // 도로 차선: 하늘색
    private static readonly Color StraightColor = new Color(1f, 1f, 1f, 0.55f);            // 교차로 직진: 흰색
    private static readonly Color LeftTurnColor = new Color(1f, 0.9f, 0.2f, 0.75f);        // 좌회전: 노랑
    private static readonly Color RightTurnColor = new Color(1f, 0.55f, 0.15f, 0.75f);     // 우회전: 주황

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;

        for (int i = 0; i < lanes.Count; i++)
        {
            RoadLane lane = lanes[i];
            List<Vector2> pts = lane.points;
            if (pts.Count < 2) continue;

            Gizmos.color = LaneColor(lane);
            for (int k = 1; k < pts.Count; k++) Gizmos.DrawLine(pts[k - 1], pts[k]);

            // 진행 방향 화살표: 차선 가운데에 하나, 긴 차선은 10칸마다
            int arrows = Mathf.Max(1, Mathf.FloorToInt(lane.length / 10f));
            for (int a = 0; a < arrows; a++)
            {
                Vector2 point, dir;
                Sample(i, lane.length * (a + 0.5f) / arrows, out point, out dir);
                Vector2 side = new Vector2(-dir.y, dir.x);
                Gizmos.DrawLine(point + dir * 0.4f, point - dir * 0.3f + side * 0.3f);
                Gizmos.DrawLine(point + dir * 0.4f, point - dir * 0.3f - side * 0.3f);
            }

#if UNITY_EDITOR
            if (drawLabels && lane.kind == RoadLaneKind.Road)
                UnityEditor.Handles.Label(PointAt(i, lane.length * 0.5f) + Vector2.up * 0.5f, "L" + i);
#endif
        }

        for (int i = 0; i < nodes.Count; i++)
        {
            RoadNode node = nodes[i];
            Gizmos.color = NodeColor(node.kind);
            Gizmos.DrawSphere(node.position, 0.28f);
#if UNITY_EDITOR
            if (drawLabels) UnityEditor.Handles.Label(node.position + new Vector2(0.35f, 0.35f), "N" + i + " " + node.kind);
#endif
        }

        // 드나드는 자리: 보라색 마름모
        Gizmos.color = new Color(0.9f, 0.3f, 1f, 1f);
        foreach (RoadAccess access in accesses)
        {
            Vector2 p = access.position;
            Gizmos.DrawLine(p + Vector2.up * 0.4f, p + Vector2.right * 0.4f);
            Gizmos.DrawLine(p + Vector2.right * 0.4f, p + Vector2.down * 0.4f);
            Gizmos.DrawLine(p + Vector2.down * 0.4f, p + Vector2.left * 0.4f);
            Gizmos.DrawLine(p + Vector2.left * 0.4f, p + Vector2.up * 0.4f);
#if UNITY_EDITOR
            if (drawLabels) UnityEditor.Handles.Label(p + new Vector2(0.45f, -0.2f), access.kind.ToString());
#endif
        }

        // 교차로 범위: 정지선까지의 네모
        Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
        foreach (RoadIntersection intersection in intersections)
            Gizmos.DrawWireCube(intersection.center, new Vector3(intersection.stopDistance * 2f, intersection.stopDistance * 2f, 0f));
    }

    private static Color LaneColor(RoadLane lane)
    {
        if (lane.kind == RoadLaneKind.Road) return RoadLaneColor;
        switch (lane.turn)
        {
            case RoadTurn.Left: return LeftTurnColor;
            case RoadTurn.Right: return RightTurnColor;
            default: return StraightColor;
        }
    }

    private static Color NodeColor(RoadNodeKind kind)
    {
        switch (kind)
        {
            case RoadNodeKind.Entry: return new Color(0.3f, 1f, 0.4f, 1f);        // 들어오는 곳: 초록
            case RoadNodeKind.Exit: return new Color(1f, 0.3f, 0.3f, 1f);         // 나가는 곳: 빨강
            case RoadNodeKind.StopLine: return Color.white;                        // 정지선: 흰색
            default: return new Color(0.6f, 0.6f, 0.65f, 1f);                      // 교차로를 빠져나온 자리: 회색
        }
    }
}
