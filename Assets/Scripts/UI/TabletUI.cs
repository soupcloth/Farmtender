using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 태블릿(패드) 화면을 열고 닫는다. 오른쪽 위의 태블릿 HUD를 클릭하거나 P를 누르면 열리고,
/// P, ESC, 바깥쪽 클릭으로 닫힌다. 열려 있는 동안 플레이어 조작은 멈춘다 (게임 시간은 계속 흐른다).
/// 패드 안의 화면들은 contentRoot 아래에 만든다.
/// </summary>
public class TabletUI : MonoBehaviour
{
    public static TabletUI Instance { get; private set; }

    /// <summary>패드가 열려 있는지 (열려 있는 동안 이동/상호작용 입력을 막는 데 쓴다).</summary>
    public static bool IsOpen { get; private set; }

    [Tooltip("패드 전체 (어두운 배경 + 패드). 닫혀 있을 때는 꺼 둔다")]
    [SerializeField] private GameObject panel;
    [Tooltip("패드 몸체. 열릴 때 살짝 커지며 나타난다")]
    [SerializeField] private RectTransform pad;
    [Tooltip("패드 화면 안에서 내용이 들어갈 자리")]
    [SerializeField] private RectTransform contentRoot;
    [SerializeField] private CanvasGroup canvasGroup;
    [Tooltip("오른쪽 위 태블릿 HUD (클릭하면 패드가 열린다)")]
    [SerializeField] private Button hudButton;
    [Tooltip("패드 바깥의 어두운 배경 (클릭하면 닫힌다)")]
    [SerializeField] private Button backdropButton;

    [Header("Open Animation")]
    [SerializeField] private KeyCode toggleKey = KeyCode.P;
    [Tooltip("열릴 때 나타나는 데 걸리는 시간(초)")]
    [Min(0f)] [SerializeField] private float openDuration = 0.12f;
    [Tooltip("열리기 시작할 때의 크기 (1이면 크기 변화 없음)")]
    [Range(0.5f, 1f)] [SerializeField] private float openStartScale = 0.94f;

    private float openProgress = 1f;

    /// <summary>패드 화면 안에서 내용이 들어갈 자리.</summary>
    public RectTransform ContentRoot => contentRoot;

    private void Awake()
    {
        Instance = this;
        IsOpen = false;
        if (panel != null) panel.SetActive(false);
        if (hudButton != null) hudButton.onClick.AddListener(Toggle);
        if (backdropButton != null) backdropButton.onClick.AddListener(Close);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            IsOpen = false;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey)) Toggle();

        if (!IsOpen) return;

        // ESC는 PauseManager가 한 곳에서 처리한다. 없는 씬에서만 여기서 닫는다
        if (Input.GetKeyDown(KeyCode.Escape) && PauseManager.Instance == null) Close();

        if (openProgress < 1f)
        {
            openProgress = openDuration > 0f ? Mathf.Min(1f, openProgress + Time.unscaledDeltaTime / openDuration) : 1f;
            ApplyOpenProgress();
        }
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (IsOpen || panel == null) return;
        if (Time.timeScale == 0f) return; // 일시정지 중
        if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen) return;
        if (BrewingUIManager.IsOpen) return;

        IsOpen = true;
        panel.transform.SetAsLastSibling(); // 다른 HUD 위에 그린다
        panel.SetActive(true);
        openProgress = 0f;
        ApplyOpenProgress();
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        if (panel != null) panel.SetActive(false);
    }

    private void ApplyOpenProgress()
    {
        float t = 1f - (1f - openProgress) * (1f - openProgress); // 끝에서 부드럽게 멈춘다
        if (canvasGroup != null) canvasGroup.alpha = t;
        if (pad != null) pad.localScale = Vector3.one * Mathf.Lerp(openStartScale, 1f, t);
    }
}
