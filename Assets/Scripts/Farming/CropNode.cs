using System.Collections;
using UnityEngine;

/// <summary>
/// 밭에 심어진 작물의 성장과 상호작용을 담당하는 스크립트입니다.
/// </summary>
public class CropNode : MonoBehaviour, IInteractable
{
    private ItemData seedData;
    private Vector3Int cellPosition;
    private bool isGrown = false;
    private int hoursGrown = 0;
    private int plantedMinute = 0; // 심은 순간의 '분'. 성장은 매 정시에 한 칸씩 오르므로 진행률 계산에 필요하다
    private int TargetGrowthHours => seedData != null ? seedData.GrowthHours : ItemData.NormalGrowthHours;

    public ItemData SeedData => seedData;
    public int HoursGrown => hoursGrown;
    public int PlantedMinute => plantedMinute;
    public Vector3Int CellPosition => cellPosition;

    public void Setup(ItemData seed, Vector3Int cellPos)
    {
        seedData = seed;
        cellPosition = cellPos;
        isGrown = false;
        hoursGrown = 0;
        plantedMinute = TimeManager.Instance != null ? Mathf.Clamp(TimeManager.Instance.Minute, 0, 59) : 0;

        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null) 
        {
            // 만약 FarmingManager에서 스프라이트가 유실되었다면 씨앗의 아이콘으로 대체
            if (sr.sprite == null && seedData != null)
            {
                sr.sprite = seedData.icon;
            }
            
            // 새싹은 확실히 눈에 띄는 연두색
            sr.color = new Color(0.2f, 1f, 0.2f, 1f); 
            // 바닥(0 미만)보다 확실히 위에 렌더링되도록 강제 설정
            sr.sortingOrder = 2; 
        }

        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnHourChanged += HandleHourPassed;
        }
    }

    private void HandleHourPassed()
    {
        hoursGrown++;
        if (hoursGrown >= TargetGrowthHours)
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnHourChanged -= HandleHourPassed;
            }
            BecomeGrown();
        }
    }

    private void BecomeGrown()
    {
        isGrown = true;
        Debug.Log($"[{gameObject.name}] 작물이 다 자랐습니다! (isGrown = true)");

        // 다 자란 상태: 작물 본연의 아이콘으로 변경하고, 색상 틴트는 하얀색(원래 색)으로!
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null && seedData != null && seedData.resultCrop != null)
        {
            if (seedData.resultCrop.icon != null)
            {
                // 정상적으로 결과물 아이콘이 있으면 사용
                sr.sprite = seedData.resultCrop.icon;
                sr.color = Color.white; 
                Debug.Log($"[{gameObject.name}] 스프라이트를 {seedData.resultCrop.icon.name} 으로 변경했습니다.");
            }
            else
            {
                // 밀(결과물)의 아이콘 데이터가 날아가서 안 보이는 버그 방어!
                // 기존 스프라이트(씨앗)를 그대로 유지하되, 다 자랐음을 알리기 위해 노란색(황금빛)으로 바꿉니다.
                sr.color = new Color(1f, 0.8f, 0f, 1f); 
                Debug.Log($"[{gameObject.name}] 결과물 아이콘이 없어서 기존 스프라이트를 황금색으로 변경했습니다.");
            }
            sr.sortingOrder = 3; // 다 자란 작물은 눈에 더 잘 띄게
        }
        else if (sr != null)
        {
            sr.color = Color.yellow; // Fallback
            Debug.Log($"[{gameObject.name}] seedData 또는 resultCrop이 없어 노란색으로 Fallback 처리했습니다.");
        }
        
        // 크기도 살짝 키워 시각적 효과 부여 (기존 1.2배 -> 1.5배로 더 크게)
        transform.localScale = new Vector3(1.5f, 1.5f, 1f);
    }

    private void OnDestroy()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnHourChanged -= HandleHourPassed;
        }
    }

    /// <summary>
    /// 성장 진행도 0~1 (분 단위로 부드럽게 증가).
    /// 성장은 매 정시에 한 칸씩 오르므로, 심은 뒤 첫 정시까지는 (60 - 심은 분)분이 걸린다.
    /// 그 실제 경과 시간을 기준으로 계산해서, 심자마자 진행률이 튀어 보이지 않게 한다.
    /// </summary>
    public float GrowthProgress
    {
        get
        {
            if (IsFullyGrown) return 1f;

            int minute = TimeManager.Instance != null ? Mathf.Clamp(TimeManager.Instance.Minute, 0, 59) : 0;
            float firstHourMinutes = 60f - plantedMinute;
            float totalMinutes = firstHourMinutes + (TargetGrowthHours - 1) * 60f;
            if (totalMinutes <= 0f) return 0f;

            float elapsed = hoursGrown <= 0
                ? Mathf.Max(0f, minute - plantedMinute)
                : firstHourMinutes + (hoursGrown - 1) * 60f + minute;
            return Mathf.Clamp01(elapsed / totalMinutes);
        }
    }

    public bool IsFullyGrown => hoursGrown >= TargetGrowthHours;
    public int RemainingHours => Mathf.Max(0, TargetGrowthHours - hoursGrown);
    public string CropName => seedData != null ? seedData.itemName : "작물";

    /// <summary>하단 HUD에 표시할 액션 프롬프트 (원래 동작 유지)</summary>
    public string GetPromptText()
    {
        if (IsFullyGrown)
        {
            if (seedData != null && seedData.resultCrop != null)
            {
                string localizedName = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText(seedData.resultCrop.itemID) : seedData.resultCrop.itemName;
                string harvestText = LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English ? "HARVEST" : "수확";
                return $"[E] {harvestText} {localizedName}";
            }
            return (LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English) ? "[E] HARVEST" : "[E] 수확하기";
        }
        else
        {
            return string.Empty; // 자라는 중일 때는 하단 HUD 텍스트를 비움
        }
    }

    /// <summary>작물 머리 위 플로팅 툴팁에 표시할 상세 정보</summary>
    public string GetTooltipText()
    {
        if (IsFullyGrown)
            return string.Empty; // 완전히 자랐을 때는 플로팅 툴팁을 띄우지 않음
        else
        {
            string localizedName = (seedData != null && seedData.resultCrop != null && LocalizationManager.Instance != null) 
                ? LocalizationManager.Instance.GetText(seedData.resultCrop.itemID) 
                : CropName;
            return $"{localizedName}\n{RemainingHours}h";
        }
    }

    public void Interact(GameObject interactor)
    {
        if (!isGrown || seedData == null || seedData.resultCrop == null) return;

        // 결과물 획득 (수량은 심은 작물 ItemData의 min~max 범위에서 무작위)
        int harvestAmount = seedData.RollHarvestAmount();
        if (InventoryManager.Instance.CanAddItem(seedData.resultCrop, harvestAmount))
        {
            InventoryManager.Instance.AddItem(seedData.resultCrop, harvestAmount);
            
            // FarmingManager에서 이 작물 추적 해제
            if (FarmingManager.Instance != null)
            {
                FarmingManager.Instance.RemoveCrop(cellPosition);
            }

            // 작물 삭제
            Destroy(gameObject);
        }
    }

    /// <summary>차에 밟혀 사라진다 (도로 밖으로 돌아가는 차가 밭을 지나갈 때).</summary>
    public void Trample()
    {
        if (FarmingManager.Instance != null) FarmingManager.Instance.RemoveCrop(cellPosition);
        Destroy(gameObject);
    }

    public void RestoreState(int savedHours, int savedPlantedMinute = 0)
    {
        hoursGrown = Mathf.Max(0, savedHours);
        plantedMinute = Mathf.Clamp(savedPlantedMinute, 0, 59);
        if (hoursGrown >= TargetGrowthHours)
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnHourChanged -= HandleHourPassed;
            }
            BecomeGrown();
        }
    }
}
