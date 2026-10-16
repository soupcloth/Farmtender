using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 상호작용 안내 문구("[E] 내려가기" 등)를 보여주는 HUD 싱글턴입니다.
/// 안내는 화면 한곳에 고정되지 않고, 상호작용할 대상의 바로 위에 작게 떠서 대상을 따라다닙니다.
/// 크기는 화면 높이에만 비례하고 UI 크기 설정(UI Scale)과는 무관합니다. 마우스 클릭을 가로채지 않습니다.
/// </summary>
[DefaultExecutionOrder(1000)] // 카메라가 이번 프레임 위치로 옮겨진 뒤에 안내 위치를 잡아야 떨리지 않는다
public class InteractionHUD : MonoBehaviour
{
    public static InteractionHUD Instance { get; private set; }

    [Header("UI References")]
    [Tooltip("상호작용 안내 문구를 표시할 Text 컴포넌트")]
    [SerializeField] private TextMeshProUGUI promptText;

    [Header("Floating Prompt")]
    [Tooltip("안내의 크기 (1 = 원래 크기). 1080p 화면 기준이며 화면 높이에 비례한다")]
    [SerializeField] private float promptScale = 0.5f;

    private RectTransform panelRect;   // 배경 패널 (글자의 부모)
    private Canvas canvas;
    private Camera mainCam;
    private Vector3 worldAnchor;       // 안내의 아래쪽 가운데가 놓일 월드 위치 (대상의 바로 위)
    private bool followWorld;
    private Transform followTarget;    // 움직이는 대상을 따라갈 때 (차량 등). 없으면 worldAnchor에 고정
    private Vector3 followOffset;
    private bool shown;                // 안내를 띄우라고 한 상태 (게임이 멈춘 동안에는 화면에서만 숨긴다)

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        canvas = GetComponentInParent<Canvas>();
        mainCam = Camera.main;

        if (promptText != null)
        {
            Transform bgTransform = promptText.transform.parent;
            if (bgTransform != null)
            {
                panelRect = bgTransform.GetComponent<RectTransform>();
                if (panelRect != null)
                {
                    // 아래쪽 가운데를 기준점으로 삼아, 안내가 대상 위쪽으로 놓이게 한다
                    panelRect.pivot = new Vector2(0.5f, 0f);
                }

                // 다른 HUD에 가려지지 않게 맨 위에 그린다
                bgTransform.SetAsLastSibling();

                // 안내가 마우스 클릭을 가로채지 않게 한다 (안내 뒤의 칸도 클릭할 수 있어야 한다)
                foreach (Graphic graphic in bgTransform.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
            }
        }

        HidePrompt();
    }

    private void LateUpdate()
    {
        // 일시정지 메뉴나 태블릿이 열려 게임이 멈춘 동안에는 안내를 숨긴다 (메뉴 위에 떠 보이지 않게)
        if (promptText != null)
        {
            bool visible = shown && !GameStopped;
            GameObject panel = PanelObject();
            if (panel.activeSelf != visible) panel.SetActive(visible);
        }

        if (followWorld) UpdatePosition();
    }

    private static bool GameStopped => Time.timeScale == 0f;

    /// <summary>
    /// 안내 문구를 대상 위에 띄웁니다. worldPosition은 안내의 아래쪽 가운데가 놓일 월드 위치입니다
    /// (보통 대상의 윗면 바로 위). 대상이 움직이면 SetAnchor로 위치만 갱신합니다.
    /// </summary>
    public void ShowPrompt(string text, Vector3 worldPosition)
    {
        if (promptText == null) return;

        promptText.text = text;
        worldAnchor = worldPosition;
        followTarget = null;
        followWorld = true;
        shown = true;

        PanelObject().SetActive(!GameStopped);
        UpdatePosition(); // 깜빡임 방지를 위해 즉시 위치 갱신
    }

    /// <summary>
    /// 안내 문구를 움직이는 대상(차량 등) 위에 띄웁니다. 매 프레임 대상의 현재 위치 + offset을 따라가므로
    /// 대상이 움직여도 끊기지 않고 부드럽게 붙어 다닙니다.
    /// </summary>
    public void ShowPrompt(string text, Transform target, Vector3 offset)
    {
        if (target == null)
        {
            ShowPrompt(text);
            return;
        }

        ShowPrompt(text, target.position + offset);
        followTarget = target;
        followOffset = offset;
    }

    /// <summary>떠 있는 안내의 위치만 바꿉니다 (대상이 움직이거나 대상이 바뀌었을 때).</summary>
    public void SetAnchor(Vector3 worldPosition)
    {
        worldAnchor = worldPosition;
        followTarget = null;
    }

    /// <summary>위치를 주지 않으면 플레이어 머리 위에 띄웁니다 (대상의 위치를 모르는 호출용).</summary>
    public void ShowPrompt(string text)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        Vector3 position = player != null ? player.transform.position + new Vector3(0f, 2.2f, 0f) : Vector3.zero;
        ShowPrompt(text, position);
    }

    /// <summary>프롬프트 텍스트를 비활성화하여 숨깁니다.</summary>
    public void HidePrompt()
    {
        if (promptText == null) return;

        promptText.text = string.Empty;
        shown = false;
        followWorld = false;
        followTarget = null;
        PanelObject().SetActive(false);
    }

    private GameObject PanelObject()
    {
        return promptText.transform.parent != null
            ? promptText.transform.parent.gameObject
            : promptText.gameObject;
    }

    private void UpdatePosition()
    {
        if (panelRect == null) return;
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;

        if (followTarget != null) worldAnchor = followTarget.position + followOffset;
        panelRect.position = mainCam.WorldToScreenPoint(worldAnchor);

        // 화면 높이에만 비례하는 크기 (UI 크기 설정이 캔버스 배율을 바꿔도 안내 크기는 그대로다)
        float canvasScale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        float size = promptScale * (Screen.height / 1080f) / canvasScale;
        panelRect.localScale = new Vector3(size, size, 1f);
    }
}
