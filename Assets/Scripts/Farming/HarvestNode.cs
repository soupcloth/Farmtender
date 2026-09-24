using System.Collections;
using UnityEngine;

/// <summary>
/// 필드에 배치되어 플레이어가 E키로 상호작용하면 아이템을 획득할 수 있는 수확 노드입니다.
/// 채집 후 즉시 파괴하거나, 일정 시간 뒤 리스폰되도록 설정할 수 있습니다.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class HarvestNode : MonoBehaviour, IInteractable
{
    [Header("Harvest Settings")]
    [Tooltip("채집 시 획득할 아이템 데이터")]
    [SerializeField] private ItemData harvestItem;

    [Tooltip("1회 채집당 획득 수량")]
    [SerializeField] private int harvestAmount = 1;

    [Header("Seed Drop Settings")]
    [Tooltip("수확 시 확률적으로 떨어질 씨앗 아이템")]
    [SerializeField] private ItemData seedItem;

    [Tooltip("씨앗이 떨어질 확률 (0.0 ~ 1.0)")]
    [SerializeField] private float seedDropChance = 0.3f;

    [Tooltip("채집 후 오브젝트를 파괴할지 여부 (respawnTime이 0보다 크면 파괴 대신 리스폰)")]
    [SerializeField] private bool destroyOnHarvest = true;

    [Tooltip("0보다 크면 파괴 대신 비활성화 후 해당 시간(초) 뒤에 리스폰")]
    [SerializeField] private float respawnTime = 0f;

    [Header("References")]
    [Tooltip("비활성화/리스폰 시 제어할 SpriteRenderer")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    private Collider2D nodeCollider;
    private bool isHarvestable = true;

    private void Awake()
    {
        nodeCollider = GetComponent<Collider2D>();

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }
    }

    // ── IInteractable ───────────────────────────────────────────

    public string GetPromptText()
    {
        if (isHarvestable && harvestItem != null)
        {
            string locName = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText(harvestItem.itemID) : harvestItem.itemName;
            string gatherText = LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English ? "GATHER" : "채집";
            return $"[E] {gatherText} {locName}";
        }

        return string.Empty;
    }

    public void Interact(GameObject player)
    {
        if (!isHarvestable || harvestItem == null) return;

        // #4 Fix: InventoryManager.Instance null 체크
        if (InventoryManager.Instance == null)
        {
            Debug.LogError($"[{name}] InventoryManager 인스턴스를 찾을 수 없습니다!", this);
            return;
        }

        // #3 Fix: AddItem 전에 CanAddItem으로 원자적 선검증
        if (!InventoryManager.Instance.CanAddItem(harvestItem, harvestAmount))
        {
            Debug.Log("인벤토리가 가득 찼습니다!");
            return;
        }

        InventoryManager.Instance.AddItem(harvestItem, harvestAmount);
        Debug.Log($"{harvestItem.itemName} x{harvestAmount} 획득!");

        // 일정 확률로 씨앗도 획득
        if (seedItem != null && Random.value <= seedDropChance)
        {
            if (InventoryManager.Instance.CanAddItem(seedItem, 1))
            {
                InventoryManager.Instance.AddItem(seedItem, 1);
                Debug.Log($"운 좋게 {seedItem.itemName}도 획득했습니다!");
            }
        }

        // 리스폰 설정이 있으면 비활성화 후 코루틴으로 재활성화
        if (respawnTime > 0f)
        {
            StartCoroutine(RespawnCoroutine());
        }
        else if (destroyOnHarvest)
        {
            Destroy(gameObject);
        }
        else
        {
            // #5 Fix: destroyOnHarvest=false, respawnTime=0 조합 시 1회만 채집 가능
            SetNodeActive(false);
        }
    }

    // ── Respawn ─────────────────────────────────────────────────

    /// <summary>
    /// 스프라이트와 콜라이더를 비활성화한 뒤,
    /// respawnTime 후 다시 활성화하여 재채집이 가능하도록 합니다.
    /// </summary>
    private IEnumerator RespawnCoroutine()
    {
        SetNodeActive(false);

        yield return new WaitForSeconds(respawnTime);

        SetNodeActive(true);
    }

    /// <summary>
    /// 노드의 시각/물리 요소를 활성화 또는 비활성화합니다.
    /// </summary>
    private void SetNodeActive(bool active)
    {
        isHarvestable = active;

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = active;
        }

        if (nodeCollider != null)
        {
            nodeCollider.enabled = active;
        }
    }
}
