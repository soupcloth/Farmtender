using UnityEngine;

public class PlayerInteraction : MonoBehaviour
{
    [Header("Detection Settings")]
    [Tooltip("플레이어 위치로부터 상호작용 감지 영역의 중심까지의 거리")]
    [SerializeField] private float interactDistance = 0.8f;

    [Tooltip("상호작용 감지 원형 영역의 반경")]
    [SerializeField] private float interactRadius = 0.5f;

    [Tooltip("상호작용 가능한 오브젝트가 위치한 레이어 마스크")]
    [SerializeField] private LayerMask interactLayer;

    [Header("Farming")]
    [SerializeField] private TileIndicator tileIndicator;

    private PlayerController playerController;
    private IInteractable currentInteractable;

    private Vector2? overrideInteractionPos = null;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
    }

    private bool isAutoTilling = false;
    private Vector3Int lastTilledCell = new Vector3Int(-9999, -9999, -9999);
    private string lastPromptText = string.Empty;
    private string lastTooltipText = string.Empty;

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen) return;
        if (BrewingUIManager.IsOpen) return; // 양조 UI가 열려 있는 동안은 상호작용/괭이질 입력 무시

        // 마우스 입력 시 상호작용 위치를 마우스 커서(제한된 거리 내)로 오버라이드
        if (!UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetAxis("Mouse X") != 0 || Input.GetAxis("Mouse Y") != 0)
            {
                Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
                Vector2 playerPos = transform.position;
                Vector2 toMouse = (Vector2)mouseWorldPos - playerPos;
                
                // 최대 상호작용 거리 제한 (캐릭터 주변)
                float maxDist = interactDistance * 1.5f; 
                if (toMouse.magnitude > maxDist)
                {
                    mouseWorldPos = playerPos + toMouse.normalized * maxDist;
                }
                overrideInteractionPos = mouseWorldPos;
            }
        }

        // 방향키 또는 WASD 입력 시 다시 캐릭터가 바라보는 정면으로 초기화
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || 
            Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow) ||
            Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || 
            Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D))
        {
            overrideInteractionPos = null;
        }

        // 1. 레이캐스트/오버랩으로 상호작용 가능한 대상 탐색
        Collider2D[] colliders = Physics2D.OverlapCircleAll(GetInteractionPosition(), interactRadius, interactLayer);
        IInteractable detected = null;
        float minDistance = float.MaxValue;

        foreach (var col in colliders)
        {
            IInteractable interactable = col.GetComponent<IInteractable>();
            if (interactable != null)
            {
                float dist = Vector3.Distance(transform.position, col.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    detected = interactable;
                }
            }
        }

        bool interactableChanged = (detected != currentInteractable);
        if (interactableChanged)
        {
            currentInteractable = detected;
        }

        // 2. 상황에 맞는 HUD 텍스트 계산
        string newPrompt = string.Empty;
        
        if (currentInteractable != null)
        {
            newPrompt = currentInteractable.GetPromptText();
        }
        else
        {
            // 씨앗 심기 가능 상태인지 확인
            if (FarmingManager.Instance != null && InventoryManager.Instance != null)
            {
                Vector3 checkPos = GetInteractionPosition();
                Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(checkPos);
                
                if (FarmingManager.Instance.IsTilled(cellPos) && !FarmingManager.Instance.HasCrop(cellPos))
                {
                    ItemData selectedItem = InventoryManager.Instance.GetSelectedItem();
                    if (selectedItem != null && selectedItem.isPlantable && InventoryManager.Instance.GetItemCount(selectedItem) > 0)
                    {
                        string locName = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText(selectedItem.itemID) : selectedItem.itemName;
                        string plantText = LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English ? "PLANT" : "심기";
                        newPrompt = $"[F] {plantText} {locName}";
                    }
                }
            }
        }

        // 3. 하단 HUD는 항상 원래대로 동작 (변경 없음)
        if (newPrompt != lastPromptText || interactableChanged)
        {
            lastPromptText = newPrompt;
            if (InteractionHUD.Instance != null)
            {
                if (string.IsNullOrEmpty(newPrompt))
                    InteractionHUD.Instance.HidePrompt();
                else
                    InteractionHUD.Instance.ShowPrompt(newPrompt);
            }
        }

        // 4. 작물(CropNode)일 때만 추가로 플로팅 툴팁 표시 (HUD 동작과 완전히 별개)
        string newTooltipText = string.Empty;
        CropNode cropNode = currentInteractable as CropNode;
        if (cropNode != null)
        {
            newTooltipText = cropNode.GetTooltipText();
        }

        if (newTooltipText != lastTooltipText || interactableChanged)
        {
            lastTooltipText = newTooltipText;
            if (FloatingTooltip.Instance != null)
            {
                if (string.IsNullOrEmpty(newTooltipText))
                {
                    FloatingTooltip.Instance.HideTooltip();
                }
                else
                {
                    // 타겟을 작물 자체가 아닌, 플레이어 앞에 생기는 '노란 박스(TileIndicator)'로 설정
                    Transform targetTransform = tileIndicator != null ? tileIndicator.transform : cropNode.transform;
                    FloatingTooltip.Instance.ShowTooltip(targetTransform, newTooltipText);
                }
            }
        }

        // 성장 진행도 바 (성장 중인 작물일 때만, 매 프레임 갱신)
        if (FloatingTooltip.Instance != null)
        {
            if (cropNode != null && !cropNode.IsFullyGrown)
                FloatingTooltip.Instance.SetProgress(cropNode.GrowthProgress);
            else
                FloatingTooltip.Instance.SetProgress(-1f);
        }

        // 4. 입력 처리 (상호작용, 심기, 괭이질)
        // [Fix #2] GetKey(누르고 있는 동안 계속 true)를 사용하면 E나 좌클릭을 누르고
        // 있는 동안 매 프레임 TryInteract()가 호출되어 같은 상호작용이 계속 재실행됨
        // (예: 거위가 매 프레임 Interacting 상태로 재진입해 공격/도망 판정이 계속 다시 뽑힘).
        // 키를 누른 "순간"에 한 번만 반응하도록 GetKeyDown/GetMouseButtonDown으로 변경.
        bool interactInput = Input.GetKeyDown(KeyCode.E) || (Input.GetMouseButtonDown(0) && !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject());
        
        if (interactInput)
        {
            if (currentInteractable != null)
            {
                TryInteract();
            }
        }

        // F키: 눈앞의 대상에 두 번째 동작(예: 바 선반의 발효통에서 술 뽑기)이 있으면 그것을 하고,
        // 없으면 평소처럼 씨앗을 심는다. 두 번째 동작은 누른 순간 한 번만 실행한다.
        ISecondaryInteractable secondary = currentInteractable as ISecondaryInteractable;
        if (secondary != null)
        {
            if (Input.GetKeyDown(KeyCode.F)) secondary.SecondaryInteract(gameObject);
        }
        else if (Input.GetKey(KeyCode.F))
        {
            TryPlantSeed();
        }

        bool tillInput = Input.GetKey(KeyCode.Space) || 
                         (Input.GetMouseButton(1) && !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject());

        if (tillInput)
        {
            if (!isAutoTilling)
            {
                isAutoTilling = true;
                lastTilledCell = new Vector3Int(-9999, -9999, -9999);
            }
            ProcessAutoTilling();
        }
        else
        {
            isAutoTilling = false;
        }

        // 매 프레임 타일 인디케이터 위치 갱신
        UpdateTileIndicator();
    }

    /// <summary>
    /// 플레이어 전방의 땅에 씨앗을 심습니다.
    /// </summary>
    private void TryPlantSeed()
    {
        if (FarmingManager.Instance == null) return;

        Vector3 checkPosition = GetInteractionPosition();
        Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(checkPosition);

        // 경작된 땅이고 작물이 없을 때만 심기 시도
        if (FarmingManager.Instance.IsTilled(cellPos) && !FarmingManager.Instance.HasCrop(cellPos))
        {
            ItemData selectedItem = InventoryManager.Instance.GetSelectedItem();
            
            if (selectedItem == null || !selectedItem.isPlantable)
            {
                return;
            }

            // 씨앗 심기 및 인벤토리 차감
            FarmingManager.Instance.PlantSeed(cellPos, selectedItem);
            InventoryManager.Instance.ConsumeSelectedItem();
        }
    }

    /// <summary>
    /// Space키를 누르고 있는 동안 바라보는 위치를 연속으로 괭이질합니다.
    /// </summary>
    private void ProcessAutoTilling()
    {
        if (FarmingManager.Instance == null) return;

        Vector3 checkPosition = GetInteractionPosition();
        Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(checkPosition);

        // 같은 칸에 반복해서 시도하는 것을 방지
        if (cellPos == lastTilledCell) return;

        bool success = FarmingManager.Instance.TryTill(cellPos);
        
        // 성공 여부와 관계없이 현재 셀을 기록하여, 키를 누르고 있는 동안 다음 칸으로 넘어갈 때까지 스킵 유지
        lastTilledCell = cellPos;
    }

    /// <summary>
    /// 플레이어 전방의 타일 좌표를 계산하여 상호작용 가능 여부에 따라 인디케이터를 표시/숨김 처리합니다.
    /// </summary>
    private void UpdateTileIndicator()
    {
        if (FarmingManager.Instance == null || tileIndicator == null) return;

        Vector3 checkPosition = GetInteractionPosition();
        Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(checkPosition);
        
        bool isInteractableTile = false;

        // 1. IInteractable 오브젝트가 있는 경우 (작물, 상자 등)
        if (currentInteractable != null)
        {
            isInteractableTile = true;
        }
        // 2. 경작 가능한 잔디 타일이거나, 이미 경작된 밭 타일인 경우
        else if (FarmingManager.Instance.IsTillable(cellPos) || FarmingManager.Instance.IsTilled(cellPos))
        {
            isInteractableTile = true;
        }

        if (isInteractableTile)
        {
            if (!tileIndicator.gameObject.activeSelf)
                tileIndicator.gameObject.SetActive(true);
            tileIndicator.UpdatePosition(cellPos);
        }
        else
        {
            if (tileIndicator.gameObject.activeSelf)
                tileIndicator.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// 현재 감지된 대상에게 상호작용을 시도합니다.
    /// </summary>
    public void TryInteract()
    {
        if (currentInteractable != null)
        {
            currentInteractable.Interact(gameObject);

            // 상호작용 후 대상이 사라졌을 수 있으므로 즉시 재감지
            currentInteractable = DetectInteractable();
            
            // 다음 Update에서 자동으로 HUD가 갱신됩니다.
        }
    }

    /// <summary>
    /// 전방 감지 범위 내에서 가장 가까운 IInteractable을 탐색합니다.
    /// </summary>
    private IInteractable DetectInteractable()
    {
        Vector2 checkPosition = GetInteractionPosition();
        Collider2D[] colliders = Physics2D.OverlapCircleAll(checkPosition, interactRadius, interactLayer);

        IInteractable closestInteractable = null;
        float closestDistance = float.MaxValue;

        foreach (Collider2D col in colliders)
        {
            if (col.TryGetComponent<IInteractable>(out var interactable) ||
                (interactable = col.GetComponentInParent<IInteractable>()) != null)
            {
                float distance = Vector2.Distance(checkPosition, col.transform.position);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestInteractable = interactable;
                }
            }
        }

        return closestInteractable;
    }

    /// <summary>
    /// 외부에서 현재 감지된 IInteractable에 접근할 수 있도록 합니다.
    /// </summary>
    public IInteractable GetCurrentInteractable()
    {
        return currentInteractable;
    }

    /// <summary>
    /// 플레이어의 현재 바라보는 방향 또는 마우스 커서를 기준으로 상호작용 감지 중심 위치를 계산합니다.
    /// </summary>
    public Vector2 GetInteractionPosition()
    {
        if (overrideInteractionPos.HasValue)
        {
            return overrideInteractionPos.Value;
        }
        return (Vector2)transform.position + GetFacingDirection() * interactDistance;
    }

    /// <summary>
    /// 캐릭터가 마지막으로 바라본 방향 벡터를 가져옵니다.
    /// PlayerController가 없거나 방향이 (0,0)인 경우 Vector2.down을 반환합니다.
    /// </summary>
    public Vector2 GetFacingDirection()
    {
        PlayerController pc = playerController != null ? playerController : GetComponent<PlayerController>();
        if (pc != null && pc.lastFacingDirection != Vector2.zero)
        {
            return pc.lastFacingDirection.normalized;
        }

        return Vector2.down;
    }

    private void OnDrawGizmosSelected()
    {
        Vector2 origin = transform.position;
        Vector2 checkPosition = GetInteractionPosition();

        // 1. 플레이어 위치부터 감지 지점까지의 조준선
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(origin, checkPosition);

        // 2. 상호작용 감지 반경 와이어 스피어
        Gizmos.DrawWireSphere(checkPosition, interactRadius);

#if UNITY_EDITOR
        // 3. 에디터 플레이 모드에서 상호작용 대상이 감지되었을 때 초록색 반투명 구체로 하이라이트
        if (Application.isPlaying && currentInteractable != null)
        {
            Gizmos.color = new Color(0f, 1f, 0f, 0.35f);
            Gizmos.DrawSphere(checkPosition, interactRadius);
        }
#endif
    }
}
