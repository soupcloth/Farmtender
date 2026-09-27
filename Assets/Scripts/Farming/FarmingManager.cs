using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 농사 시스템 전체를 관장하는 싱글턴 매니저입니다.
/// </summary>
public class FarmingManager : MonoBehaviour
{
    public static FarmingManager Instance { get; private set; }

    [Header("Tilemaps")]
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private Tilemap cropTilemap;

    [Header("Farming Tiles")]
    [SerializeField] private TileBase tilledDirtTile;
    [SerializeField] private List<TileBase> tillableTiles = new List<TileBase>();

    [Header("Crop Visuals")]
    [Tooltip("심어진 작물에 기본으로 쓰일 스프라이트 (원형)")]
    public Sprite cropSprite;

    private Dictionary<Vector3Int, GameObject> plantedCrops = new Dictionary<Vector3Int, GameObject>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    /// <summary>
    /// 월드 좌표를 셀 좌표로 변환합니다.
    /// </summary>
    public Vector3Int WorldToCellPosition(Vector3 worldPosition)
    {
        if (groundTilemap != null)
        {
            return groundTilemap.WorldToCell(worldPosition);
        }
        return Vector3Int.zero;
    }

    /// <summary>
    /// 해당 위치가 이미 경작되었는지 확인합니다.
    /// </summary>
    public bool IsTilled(Vector3Int cellPos)
    {
        return cropTilemap != null && cropTilemap.HasTile(cellPos);
    }

    /// <summary>
    /// 해당 위치가 경작 가능한 타일(Grass)인지 확인합니다.
    /// </summary>
    public bool IsTillable(Vector3Int cellPos)
    {
        if (groundTilemap == null) return false;
        TileBase currentTile = groundTilemap.GetTile(cellPos);
        return currentTile != null && tillableTiles.Contains(currentTile);
    }

    /// <summary>
    /// 해당 위치에 작물이 심어져 있는지 확인합니다.
    /// </summary>
    public bool HasCrop(Vector3Int cellPos)
    {
        return plantedCrops.ContainsKey(cellPos);
    }

    /// <summary>
    /// 특정 셀 좌표에 씨앗을 심습니다.
    /// </summary>
    /// <returns>
    /// [Fix #5] 새로 생성된 CropNode를 반환하도록 변경. 기존에는 반환값이 없어서
    /// SaveManager.LoadGame()이 "방금 생성된 노드"를 다시 FindObjectsByType으로 찾아야
    /// 했는데, ClearAllCrops()의 Destroy()는 프레임이 끝날 때까지 실제로 사라지지
    /// 않으므로 그 검색에서 파괴 예정인 옛 CropNode가 같은 셀 좌표로 먼저 잡혀
    /// RestoreState()가 잘못된(곧 사라질) 노드에 적용될 위험이 있었음. 생성한
    /// 노드를 직접 반환해 호출자가 검색 없이 바로 쓰도록 함.
    /// </returns>
    public CropNode PlantSeed(Vector3Int cellPos, ItemData seedData)
    {
        if (IsTilled(cellPos) && !HasCrop(cellPos))
        {
            Vector3 worldPos = cropTilemap.GetCellCenterWorld(cellPos);

            GameObject cropObj = new GameObject("Crop_" + seedData.itemName);
            cropObj.transform.position = worldPos;

            SpriteRenderer sr = cropObj.AddComponent<SpriteRenderer>();
            sr.sprite = cropSprite;
            sr.sortingOrder = -5; // 바닥(-10, -9)보다 위, 플레이어(5)보다 아래

            CircleCollider2D col = cropObj.AddComponent<CircleCollider2D>();
            col.radius = 0.4f;
            col.isTrigger = true; // 통과 가능
            cropObj.layer = LayerMask.NameToLayer("Interactable"); // 상호작용 레이어 설정

            CropNode cropNode = cropObj.AddComponent<CropNode>();
            cropNode.Setup(seedData, cellPos);

            plantedCrops.Add(cellPos, cropObj);
            Debug.Log($"씨앗 심기 완료: {cellPos}");

            return cropNode;
        }

        return null;
    }

    /// <summary>
    /// 작물 수확 시 추적 딕셔너리에서 제거합니다.
    /// </summary>
    public void RemoveCrop(Vector3Int cellPos)
    {
        if (plantedCrops.ContainsKey(cellPos))
        {
            plantedCrops.Remove(cellPos);
        }
    }

    /// <summary>
    /// 특정 셀 좌표의 땅을 경작(괭이질) 시도합니다.
    /// 경작이 불가한 땅이면 false를 반환합니다.
    /// </summary>
    public bool TryTill(Vector3Int cellPos)
    {
        if (groundTilemap == null || cropTilemap == null || tilledDirtTile == null)
        {
            return false;
        }

        // 1. 해당 위치의 바닥 타일 가져오기
        TileBase currentTile = groundTilemap.GetTile(cellPos);

        // 2. 해당 타일이 경작 가능한 타일(Grass)인지 확인 (불가능하면 false 반환)
        if (currentTile == null || !tillableTiles.Contains(currentTile))
        {
            return false;
        }

        // 3. 이미 경작된 타일(Dirt)이라면 연속 괭이질이 취소되진 않도록 true 반환
        if (cropTilemap.HasTile(cellPos))
        {
            return true;
        }

        // 4. 통과 시 괭이질 진행
        cropTilemap.SetTile(cellPos, tilledDirtTile);
        // Debug.Log($"괭이질 완료: {cellPos}"); // 스팸 방지를 위해 주석 처리
        return true;
    }

    /// <summary>
    /// 현재 경작된 모든 타일의 위치를 반환합니다.
    /// </summary>
    public List<Vector3Int> GetAllTilledPositions()
    {
        List<Vector3Int> positions = new List<Vector3Int>();
        if (cropTilemap != null)
        {
            BoundsInt bounds = cropTilemap.cellBounds;
            foreach (var pos in bounds.allPositionsWithin)
            {
                if (cropTilemap.HasTile(pos))
                {
                    positions.Add(pos);
                }
            }
        }
        return positions;
    }

    /// <summary>
    /// 세이브 파일로부터 경작된 땅을 복구합니다.
    /// </summary>
    public void RestoreTilledDirt(List<Vector3Int> positions)
    {
        if (cropTilemap != null && tilledDirtTile != null)
        {
            cropTilemap.ClearAllTiles(); // 기존 밭 초기화
            foreach (var pos in positions)
            {
                cropTilemap.SetTile(pos, tilledDirtTile);
            }
        }
    }

    /// <summary>
    /// 씬에 존재하는 모든 작물 객체를 파괴하고 관리 딕셔너리를 초기화합니다. (불러오기 용도)
    /// </summary>
    public void ClearAllCrops()
    {
        foreach (var kvp in plantedCrops)
        {
            if (kvp.Value != null)
            {
                Destroy(kvp.Value);
            }
        }
        plantedCrops.Clear();
    }
}
