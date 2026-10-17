using UnityEngine;

// 보행 지도를 씬 화면에 그린다 (기즈모를 켜면 게임 화면에서도 보인다).
// 도보는 연두색, 횡단보도는 흰색 점선, 펍 정문 길은 주황색. 맵 끝은 초록 공, 펍 정문은 주황 공.
public partial class WalkGraph
{
    [Header("Debug Drawing")]
    [Tooltip("씬 화면에 보행 지도를 그린다")]
    public bool drawGizmos = true;

    private static readonly Color SidewalkColor = new Color(0.6f, 1f, 0.4f, 0.85f);
    private static readonly Color CrosswalkColor = new Color(1f, 1f, 1f, 0.95f);
    private static readonly Color DoorPathColor = new Color(1f, 0.6f, 0.2f, 0.95f);

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;

        foreach (WalkEdge edge in edges)
        {
            Vector2 a = nodes[edge.a].position, b = nodes[edge.b].position;
            if (edge.kind == WalkEdgeKind.Crosswalk)
            {
                // 횡단보도: 점선으로, 폭도 함께 보여 준다. 사람이 건너려고 알린 횡단보도는 주황색 (차가 그 앞에서 선다)
                bool claimed = registeredTraffic != null && edge.crosswalk >= 0 && edge.crosswalk < registeredTraffic.Crosswalks.Count
                    && registeredTraffic.Crosswalks[edge.crosswalk].claims > 0;
                Gizmos.color = claimed ? new Color(1f, 0.55f, 0.1f, 1f) : CrosswalkColor;
                int dashes = Mathf.Max(2, Mathf.RoundToInt(Vector2.Distance(a, b) / 0.4f));
                for (int i = 0; i < dashes; i += 2)
                    Gizmos.DrawLine(Vector2.Lerp(a, b, (float)i / dashes), Vector2.Lerp(a, b, (float)(i + 1) / dashes));
                Vector2 dir = (b - a).normalized;
                Vector2 across = new Vector2(-dir.y, dir.x) * crosswalkHalfWidth;
                Gizmos.DrawLine(a + across, b + across);
                Gizmos.DrawLine(a - across, b - across);
            }
            else
            {
                Gizmos.color = edge.kind == WalkEdgeKind.DoorPath ? DoorPathColor : SidewalkColor;
                Gizmos.DrawLine(a, b);
            }
        }

        foreach (WalkNode node in nodes)
        {
            if (node.kind == WalkNodeKind.Junction) { Gizmos.color = SidewalkColor; Gizmos.DrawSphere(node.position, 0.12f); }
            else if (node.kind == WalkNodeKind.End) { Gizmos.color = new Color(0.2f, 1f, 0.3f, 1f); Gizmos.DrawSphere(node.position, 0.35f); }
            else { Gizmos.color = DoorPathColor; Gizmos.DrawSphere(node.position, 0.35f); }
        }
    }
}
