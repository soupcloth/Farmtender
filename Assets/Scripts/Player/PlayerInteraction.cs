using UnityEngine;

/// <summary>
/// 플레이어의 상호작용. 대상을 고르는 기준이 입력 장치에 따라 다르다.
///
///  - 키보드 (E, F): 캐릭터 근처에서 가장 알맞은 대상을 쓴다. 커서가 어디 있든 상관없다.
///    단, 작물처럼 칸에 놓인 것은 근처에 있어도 잡지 않고 노란 칸(커서)으로 가리켜야 한다.
///    문, 계단, 솥, 발효통처럼 다가가서 누르는 것들은 키보드만으로 조작할 수 있다.
///    근처에 대상이 없으면 커서가 가리키는 대상을 쓴다.
///  - 마우스 (좌클릭 = E, 우클릭 = F): 커서가 가리키는 칸의 대상을 쓴다.
///  - 농사 (심기, 괭이질): 칸을 정확히 골라야 하므로 항상 커서가 가리키는 칸(노란 표시)을 쓴다.
///
/// 커서로 고를 수 있는 범위는 캐릭터가 선 칸을 중심으로 한 네모(기본 5x5칸)다.
/// 커서가 범위 밖에 있으면 커서에서 가장 가까운 가장자리 칸을 고르고, 노란 표시를 반투명하게 보여준다.
/// </summary>
public class PlayerInteraction : MonoBehaviour
{
    [Header("Cursor (마우스로 칸 고르기)")]
    [Tooltip("커서로 고를 수 있는 범위: 캐릭터가 선 칸에서 상하좌우로 몇 칸까지 (2면 5x5칸)")]
    [SerializeField] private int cursorReachCells = 2;

    [Tooltip("커서가 가리키는 칸에서 상호작용 대상을 찾는 반경")]
    [SerializeField] private float interactRadius = 0.5f;

    [Tooltip("커서가 범위 밖일 때 노란 표시의 불투명도 (범위 안일 때의 몇 배인지)")]
    [Range(0.1f, 1f)] [SerializeField] private float outOfReachAlpha = 0.4f;

    [Header("Keyboard (E / F: 캐릭터 근처의 대상)")]
    [Tooltip("캐릭터에서 이 거리 안에 있는 대상을 E/F로 조작할 수 있다")]
    [SerializeField] private float nearbyRange = 1.5f;

    [Tooltip("캐릭터가 바라보는 쪽에 있는 대상을 얼마나 우선할지 (0이면 무조건 가장 가까운 것)")]
    [SerializeField] private float facingBonus = 0.6f;

    [Tooltip("캐릭터의 발(위치 기준점)에서 몸 중심까지의 높이. 근처 대상을 찾을 때 기준점으로 쓴다")]
    [SerializeField] private float bodyCenterHeight = 0.4f;

    [Tooltip("안내 문구를 대상의 윗면에서 얼마나 띄울지")]
    [SerializeField] private float promptGap = 0.2f;

    [Tooltip("키보드 대상을 둘러싸는 테두리의 색 (게임 UI의 금색 계열)")]
    [SerializeField] private Color markerColor = new Color(1f, 0.80f, 0.36f, 0.75f);

    [Tooltip("상호작용 가능한 오브젝트가 위치한 레이어 마스크")]
    [SerializeField] private LayerMask interactLayer;

    [Header("Farming")]
    [SerializeField] private TileIndicator tileIndicator;

    private PlayerController playerController;

    // 키보드(E/F)가 조작할 대상: 근처 대상, 없으면 커서가 가리키는 대상. 안내 문구도 이 대상의 것을 보여준다.
    private IInteractable currentInteractable;
    private Collider2D currentCollider;

    // 마우스 클릭이 조작할 대상: 커서가 가리키는 칸의 대상
    private IInteractable cursorInteractable;

    // 커서가 가리키는 칸의 중심 (범위 밖이면 가장 가까운 가장자리 칸)과, 커서가 범위 밖인지
    private Vector2 cursorCellCenter;
    private bool hasCursorCell;
    private bool cursorOutOfReach;
    // 커서가 UI 위에 있을 때 유지할, 캐릭터 칸 기준의 칸 차이
    private Vector2Int cursorCellOffset;

    private bool isAutoTilling = false;
    private Vector3Int lastTilledCell = new Vector3Int(-9999, -9999, -9999);
    private string lastPromptText = string.Empty;
    private string lastTooltipText = string.Empty;

    // 노란 표시의 원래 색 (반투명 처리 뒤 되돌리기 위해)
    private SpriteRenderer[] indicatorRenderers;
    private Color[] indicatorBaseColors;

    // 키보드 대상 표시 (대상을 둘러싸는 얇은 테두리)
    private Transform markerRoot;
    private Transform[] markerBars;
    private static Sprite markerSprite;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
    }

    private void OnDisable()
    {
        // 운전 중처럼 상호작용이 꺼진 동안에는 대상 표시를 숨긴다
        if (markerRoot != null) markerRoot.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (markerRoot != null) Destroy(markerRoot.gameObject);
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen) return;
        if (BrewingUIManager.IsOpen) return; // 양조 UI가 열려 있는 동안은 상호작용/괭이질 입력 무시
        if (TabletUI.IsOpen) return; // 태블릿(패드)이 열려 있는 동안도 마찬가지

        bool pointerOverUI = UnityEngine.EventSystems.EventSystem.current != null
            && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

        // 1. 대상 찾기: 커서가 가리키는 칸과 그 칸의 대상, 캐릭터 근처의 대상
        UpdateCursorCell(pointerOverUI);

        Collider2D cursorCollider;
        cursorInteractable = FindAtCursor(out cursorCollider);

        Collider2D nearbyCollider;
        IInteractable nearby = FindNearby(out nearbyCollider);

        IInteractable keyboardTarget = nearby != null ? nearby : cursorInteractable;
        Collider2D keyboardCollider = nearby != null ? nearbyCollider : cursorCollider;

        bool interactableChanged = keyboardTarget != currentInteractable;
        currentInteractable = keyboardTarget;
        currentCollider = keyboardCollider;

        // 2. 안내 문구: 키보드 대상의 안내. 대상이 없으면 심을 수 있는 칸인지 확인한다
        string newPrompt = string.Empty;

        if (currentInteractable != null)
        {
            newPrompt = currentInteractable.GetPromptText();
        }
        else if (FarmingManager.Instance != null && InventoryManager.Instance != null)
        {
            Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(GetInteractionPosition());

            if (FarmingManager.Instance.IsTilled(cellPos) && !FarmingManager.Instance.HasCrop(cellPos))
            {
                ItemData selectedItem = InventoryManager.Instance.GetSelectedItem();
                if (selectedItem != null && selectedItem.isPlantable && InventoryManager.Instance.GetItemCount(selectedItem) > 0)
                {
                    string locName = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText(selectedItem.itemID) : selectedItem.itemName;
                    string plantText = LocalizationManager.Instance != null && LocalizationManager.Instance.currentLanguage == LocalizationManager.Language.English ? "PLANT" : "심기";
                    newPrompt = "[F] " + plantText + " " + locName;
                }
            }
        }

        // 안내는 대상의 바로 위에 뜬다 (대상이 없는 심기 안내는 노란 칸 위)
        Vector3 promptAnchor = currentCollider != null && currentInteractable != null
            ? new Vector3(currentCollider.bounds.center.x, currentCollider.bounds.max.y + promptGap, 0f)
            : new Vector3(cursorCellCenter.x, cursorCellCenter.y + 0.5f + promptGap, 0f);

        if (newPrompt != lastPromptText || interactableChanged)
        {
            lastPromptText = newPrompt;
            if (InteractionHUD.Instance != null)
            {
                if (string.IsNullOrEmpty(newPrompt))
                    InteractionHUD.Instance.HidePrompt();
                else
                    InteractionHUD.Instance.ShowPrompt(newPrompt, promptAnchor);
            }
        }
        else if (!string.IsNullOrEmpty(newPrompt) && InteractionHUD.Instance != null)
        {
            InteractionHUD.Instance.SetAnchor(promptAnchor); // 같은 안내가 떠 있는 동안에도 위치는 따라간다
        }

        // 3. 작물 정보(머리 위 툴팁과 성장 진행도): 커서가 가리키는 작물, 없으면 근처의 작물
        CropNode cropNode = cursorInteractable as CropNode;
        if (cropNode == null) cropNode = currentInteractable as CropNode;

        string newTooltipText = cropNode != null ? cropNode.GetTooltipText() : string.Empty;
        if (newTooltipText != lastTooltipText || interactableChanged)
        {
            lastTooltipText = newTooltipText;
            if (FloatingTooltip.Instance != null)
            {
                if (string.IsNullOrEmpty(newTooltipText))
                    FloatingTooltip.Instance.HideTooltip();
                else
                    FloatingTooltip.Instance.ShowTooltip(cropNode.transform, newTooltipText);
            }
        }

        if (FloatingTooltip.Instance != null)
        {
            if (cropNode != null && !cropNode.IsFullyGrown)
                FloatingTooltip.Instance.SetProgress(cropNode.GrowthProgress);
            else
                FloatingTooltip.Instance.SetProgress(-1f);
        }

        // 4. 입력 처리. 누른 순간에 한 번만 반응한다 (누르고 있는 동안 계속 실행되지 않게).
        //    E키는 근처 대상(키보드 대상), 좌클릭은 커서가 가리키는 대상.
        if (Input.GetKeyDown(KeyCode.E))
        {
            if (currentInteractable != null) currentInteractable.Interact(gameObject);
        }
        else if (Input.GetMouseButtonDown(0) && !pointerOverUI)
        {
            if (cursorInteractable != null) cursorInteractable.Interact(gameObject);
        }

        // F키 / 우클릭: 대상에 두 번째 동작(예: 바 선반의 발효통에서 술 뽑기)이 있으면 그것을 하고,
        // 없으면 커서가 가리키는 칸에 씨앗을 심는다 (누르고 있는 동안 계속 심는다).
        ISecondaryInteractable keySecondary = currentInteractable as ISecondaryInteractable;
        ISecondaryInteractable cursorSecondary = cursorInteractable as ISecondaryInteractable;
        bool rightHeld = Input.GetMouseButton(1) && !pointerOverUI;
        bool rightDown = Input.GetMouseButtonDown(1) && !pointerOverUI;

        if (keySecondary != null && Input.GetKeyDown(KeyCode.F))
        {
            keySecondary.SecondaryInteract(gameObject);
        }
        else if (cursorSecondary != null && rightDown)
        {
            cursorSecondary.SecondaryInteract(gameObject);
        }
        else if ((keySecondary == null && Input.GetKey(KeyCode.F)) || (cursorSecondary == null && rightHeld))
        {
            TryPlantSeed();
        }

        // 괭이질은 Space로만 한다
        if (Input.GetKey(KeyCode.Space))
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

        UpdateTileIndicator();
        UpdateTargetMarker();
    }

    // ═══════════════════════════════════════════════════════════
    //  대상 찾기
    // ═══════════════════════════════════════════════════════════

    private static Vector2Int CellOf(Vector2 worldPosition)
    {
        return new Vector2Int(Mathf.FloorToInt(worldPosition.x), Mathf.FloorToInt(worldPosition.y));
    }

    /// <summary>
    /// 커서가 가리키는 칸을 구한다. 범위는 캐릭터가 선 칸을 중심으로 한 네모이고,
    /// 커서가 범위 밖이면 가로와 세로를 따로 맞춰 가장 가까운 가장자리 칸을 고른다.
    /// (그래서 범위 밖에서 커서를 옆으로 움직이면 고른 칸도 가장자리를 따라 한 칸씩 움직인다)
    /// 커서가 UI 위에 있으면 마지막으로 고른 칸 차이를 유지한다.
    /// </summary>
    private void UpdateCursorCell(bool pointerOverUI)
    {
        Vector2Int playerCell = CellOf(transform.position);

        if (!pointerOverUI && Camera.main != null)
        {
            Vector2 mouseWorld = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2Int rawOffset = CellOf(mouseWorld) - playerCell;
            int reach = Mathf.Max(0, cursorReachCells);

            cursorCellOffset = new Vector2Int(
                Mathf.Clamp(rawOffset.x, -reach, reach),
                Mathf.Clamp(rawOffset.y, -reach, reach));
            cursorOutOfReach = cursorCellOffset != rawOffset;
            hasCursorCell = true;
        }

        if (hasCursorCell)
        {
            Vector2Int cell = playerCell + cursorCellOffset;
            cursorCellCenter = new Vector2(cell.x + 0.5f, cell.y + 0.5f);
        }
    }

    // 커서가 가리키는 칸에 있는 대상. 그 칸의 중심에 가장 가까운 것을 고른다.
    private IInteractable FindAtCursor(out Collider2D foundCollider)
    {
        foundCollider = null;
        if (!hasCursorCell) return null;

        Collider2D[] colliders = Physics2D.OverlapCircleAll(cursorCellCenter, interactRadius, interactLayer);

        IInteractable best = null;
        float bestDistance = float.MaxValue;
        foreach (Collider2D col in colliders)
        {
            IInteractable interactable = GetInteractable(col);
            if (interactable == null) continue;

            float distance = Vector2.Distance(cursorCellCenter, col.ClosestPoint(cursorCellCenter));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = interactable;
                foundCollider = col;
            }
        }
        return best;
    }

    /// <summary>
    /// 캐릭터 근처의 대상. 가까울수록, 그리고 캐릭터가 바라보는 쪽에 있을수록 우선한다.
    /// 큰 물체(발효통, 계단)도 공평하게 재도록 물체의 중심이 아니라 가장 가까운 면까지의 거리를 쓴다.
    /// </summary>
    private IInteractable FindNearby(out Collider2D foundCollider)
    {
        foundCollider = null;

        Vector2 center = (Vector2)transform.position + Vector2.up * bodyCenterHeight;
        Vector2 facing = GetFacingDirection();
        Collider2D[] colliders = Physics2D.OverlapCircleAll(center, nearbyRange, interactLayer);

        IInteractable best = null;
        float bestScore = float.MaxValue;
        foreach (Collider2D col in colliders)
        {
            IInteractable interactable = GetInteractable(col);
            if (interactable == null) continue;

            // 작물처럼 칸에 놓인 것들은 근처에 있다고 잡지 않는다. 노란 칸(커서)으로 가리켜야 한다.
            if (interactable is CropNode || interactable is HarvestNode) continue;

            Vector2 closest = col.ClosestPoint(center);
            Vector2 toTarget = closest - center;
            float distance = toTarget.magnitude;

            // 겹쳐 서 있으면(거리 0) 방향을 알 수 없으니 물체 중심 쪽을 본다
            Vector2 direction = distance > 0.01f ? toTarget / distance : ((Vector2)col.bounds.center - center).normalized;
            float score = distance - facingBonus * Vector2.Dot(facing, direction);

            if (score < bestScore)
            {
                bestScore = score;
                best = interactable;
                foundCollider = col;
            }
        }
        return best;
    }

    private static IInteractable GetInteractable(Collider2D col)
    {
        if (col == null) return null;
        if (col.TryGetComponent<IInteractable>(out IInteractable interactable)) return interactable;
        return col.GetComponentInParent<IInteractable>();
    }

    // ═══════════════════════════════════════════════════════════
    //  농사 (커서가 가리키는 칸)
    // ═══════════════════════════════════════════════════════════

    /// <summary>커서가 가리키는 칸에 씨앗을 심습니다.</summary>
    private void TryPlantSeed()
    {
        if (FarmingManager.Instance == null || InventoryManager.Instance == null) return;

        Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(GetInteractionPosition());

        // 경작된 땅이고 작물이 없을 때만 심기 시도
        if (FarmingManager.Instance.IsTilled(cellPos) && !FarmingManager.Instance.HasCrop(cellPos))
        {
            ItemData selectedItem = InventoryManager.Instance.GetSelectedItem();
            if (selectedItem == null || !selectedItem.isPlantable) return;

            // 씨앗 심기 및 인벤토리 차감
            FarmingManager.Instance.PlantSeed(cellPos, selectedItem);
            InventoryManager.Instance.ConsumeSelectedItem();
        }
    }

    /// <summary>Space키를 누르고 있는 동안 커서가 가리키는 칸을 연속으로 괭이질합니다.</summary>
    private void ProcessAutoTilling()
    {
        if (FarmingManager.Instance == null) return;

        Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(GetInteractionPosition());

        // 같은 칸에 반복해서 시도하는 것을 방지
        if (cellPos == lastTilledCell) return;

        FarmingManager.Instance.TryTill(cellPos);

        // 성공 여부와 관계없이 현재 셀을 기록하여, 키를 누르고 있는 동안 다음 칸으로 넘어갈 때까지 스킵 유지
        lastTilledCell = cellPos;
    }

    /// <summary>
    /// 노란 표시(커서가 가리키는 칸)를 갱신합니다. 그 칸에 대상이 있거나 밭으로 쓸 수 있는 칸일 때만 보이고,
    /// 커서가 닿는 범위 밖에 있어서 가장자리 칸을 대신 고른 경우에는 반투명하게 보입니다.
    /// </summary>
    private void UpdateTileIndicator()
    {
        if (FarmingManager.Instance == null || tileIndicator == null) return;

        Vector3Int cellPos = FarmingManager.Instance.WorldToCellPosition(GetInteractionPosition());

        bool show = cursorInteractable != null
            || FarmingManager.Instance.IsTillable(cellPos)
            || FarmingManager.Instance.IsTilled(cellPos);

        if (tileIndicator.gameObject.activeSelf != show)
            tileIndicator.gameObject.SetActive(show);
        if (!show) return;

        tileIndicator.UpdatePosition(cellPos);

        if (indicatorRenderers == null)
        {
            indicatorRenderers = tileIndicator.GetComponentsInChildren<SpriteRenderer>(true);
            indicatorBaseColors = new Color[indicatorRenderers.Length];
            for (int i = 0; i < indicatorRenderers.Length; i++) indicatorBaseColors[i] = indicatorRenderers[i].color;
        }

        float alphaScale = cursorOutOfReach ? outOfReachAlpha : 1f;
        for (int i = 0; i < indicatorRenderers.Length; i++)
        {
            if (indicatorRenderers[i] == null) continue;
            Color c = indicatorBaseColors[i];
            indicatorRenderers[i].color = new Color(c.r, c.g, c.b, c.a * alphaScale);
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  키보드 대상 표시 (E/F가 조작할 대상을 둘러싸는 테두리)
    // ═══════════════════════════════════════════════════════════

    private void UpdateTargetMarker()
    {
        bool show = currentInteractable != null && currentCollider != null;

        if (!show)
        {
            if (markerRoot != null && markerRoot.gameObject.activeSelf) markerRoot.gameObject.SetActive(false);
            return;
        }

        if (markerRoot == null) BuildTargetMarker();
        if (!markerRoot.gameObject.activeSelf) markerRoot.gameObject.SetActive(true);

        Bounds bounds = currentCollider.bounds;
        const float Padding = 0.1f;
        const float Thickness = 0.07f;
        float w = bounds.size.x + Padding * 2f;
        float h = bounds.size.y + Padding * 2f;
        Vector3 c = new Vector3(bounds.center.x, bounds.center.y, 0f);

        // 위, 아래, 왼쪽, 오른쪽 막대
        markerBars[0].position = c + new Vector3(0f, h * 0.5f, 0f);
        markerBars[0].localScale = new Vector3(w + Thickness, Thickness, 1f);
        markerBars[1].position = c + new Vector3(0f, -h * 0.5f, 0f);
        markerBars[1].localScale = new Vector3(w + Thickness, Thickness, 1f);
        markerBars[2].position = c + new Vector3(-w * 0.5f, 0f, 0f);
        markerBars[2].localScale = new Vector3(Thickness, h + Thickness, 1f);
        markerBars[3].position = c + new Vector3(w * 0.5f, 0f, 0f);
        markerBars[3].localScale = new Vector3(Thickness, h + Thickness, 1f);
    }

    private void BuildTargetMarker()
    {
        if (markerSprite == null)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            tex.filterMode = FilterMode.Point;
            markerSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        }

        markerRoot = new GameObject("Interact_Target_Marker").transform;
        markerBars = new Transform[4];
        for (int i = 0; i < markerBars.Length; i++)
        {
            GameObject bar = new GameObject("Bar");
            bar.transform.SetParent(markerRoot, false);
            SpriteRenderer sr = bar.AddComponent<SpriteRenderer>();
            sr.sprite = markerSprite;
            sr.color = markerColor;
            sr.sortingOrder = 20; // 대상과 플레이어 위에 보이게
            markerBars[i] = bar.transform;
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  외부에서 쓰는 기능
    // ═══════════════════════════════════════════════════════════

    /// <summary>키보드 대상(근처 대상, 없으면 커서 대상)에게 상호작용을 시도합니다.</summary>
    public void TryInteract()
    {
        if (currentInteractable != null) currentInteractable.Interact(gameObject);
    }

    /// <summary>외부에서 현재 키보드 대상에 접근할 수 있도록 합니다.</summary>
    public IInteractable GetCurrentInteractable()
    {
        return currentInteractable;
    }

    /// <summary>
    /// 상호작용 칸의 중심 위치: 커서가 가리키는 칸(범위 밖이면 가장 가까운 가장자리 칸).
    /// 아직 커서 위치를 모르면 캐릭터가 바라보는 쪽 한 칸.
    /// </summary>
    public Vector2 GetInteractionPosition()
    {
        if (hasCursorCell) return cursorCellCenter;
        return (Vector2)transform.position + GetFacingDirection();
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
        // 키보드로 조작할 수 있는 근처 범위
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere((Vector2)transform.position + Vector2.up * bodyCenterHeight, nearbyRange);

        // 커서로 고를 수 있는 네모 범위
        Vector2Int playerCell = CellOf(transform.position);
        float size = cursorReachCells * 2 + 1;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(new Vector3(playerCell.x + 0.5f, playerCell.y + 0.5f, 0f), new Vector3(size, size, 0f));

        if (Application.isPlaying && hasCursorCell)
            Gizmos.DrawWireSphere(cursorCellCenter, interactRadius);
    }
}
