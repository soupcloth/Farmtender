using System.Collections.Generic;
using UnityEngine;

public class FullInventoryUI : MonoBehaviour
{
    public static FullInventoryUI Instance { get; private set; }

    public bool isOpen = false;
    public int cursorIndex = 0;
    
    public RectTransform hoverOutlineRect; // 키보드 조작 커서 (흰색 테두리)
    public List<SlotUI> allSlots = new List<SlotUI>();
    
    public GameObject inventoryPanel; 

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    private void Start()
    {
        if (inventoryPanel != null)
            inventoryPanel.SetActive(isOpen);
            
        if (hoverOutlineRect != null)
            hoverOutlineRect.gameObject.SetActive(false);

        // 씬 재생성 없이 크기를 바로 키우기 위한 강제 리사이즈 코드
        if (inventoryPanel != null)
        {
            RectTransform panelRt = inventoryPanel.GetComponent<RectTransform>();
            if (panelRt != null) panelRt.sizeDelta = new Vector2(750f, 750f);

            UnityEngine.UI.GridLayoutGroup grid = inventoryPanel.GetComponent<UnityEngine.UI.GridLayoutGroup>();
            if (grid != null)
            {
                grid.cellSize = new Vector2(110f, 110f);
                grid.spacing = new Vector2(20f, 20f);
                grid.padding = new RectOffset(40, 40, 40, 40);
            }

            // 가방 창 불투명도 1.0(완전 불투명) 및 더 밝은 회색으로 변경
            UnityEngine.UI.Image panelBg = inventoryPanel.GetComponent<UnityEngine.UI.Image>();
            if (panelBg != null)
            {
                panelBg.color = new Color(0.35f, 0.35f, 0.35f, 1f);
            }
        }
        if (hoverOutlineRect != null)
        {
            hoverOutlineRect.sizeDelta = new Vector2(122f, 122f); // 슬롯보다 약간 크게
        }

        if (allSlots != null)
        {
            for (int i = 0; i < allSlots.Count; i++)
            {
                if (allSlots[i] != null) 
                {
                    allSlots[i].slotType = SlotType.Inventory;
                    allSlots[i].slotIndex = i; // 인덱스 강제 부여
                }
            }
        }

        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged += RefreshAllSlots;
        }
        
        RefreshAllSlots();
        UpdateCursorPosition();
        
        if (inventoryPanel != null)
        {
            inventoryPanel.SetActive(false); // 시작 시 인벤토리 창만 꺼둠
        }
    }

    private void OnDestroy()
    {
        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.OnInventoryChanged -= RefreshAllSlots;
        }
    }

    public void RefreshAllSlots()
    {
        if (InventoryManager.Instance == null) return;
        var inventorySlots = InventoryManager.Instance.slots;
        
        for (int i = 0; i < allSlots.Count; i++)
        {
            if (allSlots[i] == null) continue;
            
            if (i < inventorySlots.Length)
            {
                ItemData item = inventorySlots[i].item;
                int count = inventorySlots[i].count;
                
                // 유령 아이템 방어 로직 추가
                if (count <= 0) item = null;
                
                allSlots[i].UpdateSlot(item, count);
            }
        }
    }

    /// <summary>
    /// [Fix #6] 인벤토리를 열거나 닫습니다. I키 토글과 PauseManager의 ESC 처리가
    /// 모두 이 메서드를 통해서만 상태를 바꾸도록 하여, 두 스크립트가 각자
    /// Input.GetKeyDown(Escape)를 검사하던 실행 순서 의존 버그를 제거합니다.
    /// </summary>
    public void SetOpen(bool open)
    {
        isOpen = open;

        if (inventoryPanel != null)
        {
            inventoryPanel.SetActive(isOpen);
        }

        if (isOpen)
        {
            if (hoverOutlineRect != null) hoverOutlineRect.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            UpdateCursorPosition();
            RefreshAllSlots();
        }
        else
        {
            if (hoverOutlineRect != null) hoverOutlineRect.gameObject.SetActive(false);
        }
    }

    // [Fix #6] 기존에는 이 스크립트와 PauseManager가 각자 Input.GetKeyDown(Escape)를
    // 독립적으로 검사했음. 인벤토리가 열린 상태에서 ESC를 누르면 "어느 스크립트의
    // Update()가 이번 프레임에 먼저 실행되는가"(스크립트 실행 순서, 즉 정의되지 않은
    // 순서)에 따라 결과가 달라졌음:
    //  - FullInventoryUI가 먼저 실행되면: 인벤토리를 닫은 뒤, PauseManager가 그 시점의
    //    isOpen(이미 false)을 보고 일시정지 메뉴까지 열어버림.
    //  - PauseManager가 먼저 실행되면: isOpen이 아직 true이므로 조기 반환하고,
    //    그 다음 FullInventoryUI가 인벤토리만 닫음(의도한 동작).
    // ESC 처리를 PauseManager 한 곳으로 모으고, 여기서는 SetOpen()만 외부에 공개해
    // 순서에 관계없이 항상 "인벤토리만 닫힘"이 보장되도록 함.
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.I) && !TabletUI.IsOpen) // 태블릿이 열려 있는 동안은 인벤토리를 열지 않는다
        {
            SetOpen(!isOpen);
        }

        if (isOpen)
        {
            // 화살표 키 및 WASD로 커서 이동
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) MoveCursor(-5);
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) MoveCursor(5);
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) MoveCursor(-1);
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) MoveCursor(1);

            // 스페이스바로 현재 선택된 퀵바 슬롯과 링크(세팅)
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (InventoryManager.Instance != null && InventoryUI.Instance != null)
                {
                    InventoryManager.Instance.LinkQuickbarSlot(InventoryUI.Instance.CurrentSelectedIndex, cursorIndex);
                    // 퀵바 UI는 이벤트로 자동 갱신됨
                }
            }
        }
    }

    private void MoveCursor(int offset)
    {
        int newIndex = cursorIndex + offset;
        
        // 그리드 5x5 기준 좌/우 끝에서 반대편으로 넘어가지 않도록 방지
        if (offset == 1 && cursorIndex % 5 == 4) return;
        if (offset == -1 && cursorIndex % 5 == 0) return;

        SetCursorIndex(newIndex);
    }

    public void SetCursorIndex(int index)
    {
        if (index >= 0 && index < allSlots.Count)
        {
            cursorIndex = index;
            UpdateCursorPosition();
        }
    }

    private void UpdateCursorPosition()
    {
        if (hoverOutlineRect != null && allSlots.Count > cursorIndex && allSlots[cursorIndex] != null)
        {
            // Grid Layout 간섭을 완벽히 피하기 위해 대상 슬롯의 자식으로 편입시키고 로컬 위치를 0,0으로 맞춤
            hoverOutlineRect.SetParent(allSlots[cursorIndex].transform, false);
            hoverOutlineRect.anchoredPosition = Vector2.zero;
        }
    }
}
