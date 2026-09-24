using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 농사 시스템에서 현재 타겟팅된 타일의 위치를 시각적으로 표시하는 인디케이터입니다.
/// </summary>
public class TileIndicator : MonoBehaviour
{
    [SerializeField] private Tilemap targetTilemap;

    /// <summary>
    /// 지정된 셀 좌표의 중앙으로 인디케이터 위치를 스냅(이동)시킵니다.
    /// </summary>
    public void UpdatePosition(Vector3Int cellPos)
    {
        if (targetTilemap == null) return;
        
        // 셀 좌표의 중앙 월드 좌표로 이동
        transform.position = targetTilemap.GetCellCenterWorld(cellPos);
    }
}
