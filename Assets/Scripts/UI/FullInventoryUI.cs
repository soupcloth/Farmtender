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

    private void Update()
    {
        // I키나 ESC키로 토글
        if (Input.GetKeyDown(KeyCode.I) || (isOpen && Input.GetKeyDown(KeyCode.Escape)))
        {
            isOpen = !isOpen;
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
