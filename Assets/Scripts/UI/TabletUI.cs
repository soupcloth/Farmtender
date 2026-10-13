using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 태블릿(패드) 화면을 열고 닫는다. 오른쪽 위의 태블릿 HUD를 클릭하거나 R을 누르면,
/// 그 태블릿을 집어 든 것처럼 HUD 자리에서 화면 가운데로 커지며 나타난다.
/// R, ESC, 바깥쪽 클릭으로 닫으면 다시 오른쪽 위로 작아지며 돌아간다.
/// 열려 있는 동안 게임 시간은 멈추고 플레이어 조작도 막힌다.
/// 패드 안의 화면들은 contentRoot 아래에 만든다.
/// </summary>
public class TabletUI : MonoBehaviour
{
    public static TabletUI Instance { get; private set; }

    /// <summary>패드가 열려 있는지 (열려 있는 동안 이동/상호작용 입력을 막는 데 쓴다).</summary>
    public static bool IsOpen { get; private set; }

    [Header("Pad")]
    [Tooltip("패드 전체 (어두운 배경 + 패드). 닫혀 있을 때는 꺼 둔다")]
    [SerializeField] private GameObject panel;
    [SerializeField] private CanvasGroup panelGroup;
    [Tooltip("패드 몸체. HUD 자리에서 화면 가운데로 커지며 나타난다")]
    [SerializeField] private RectTransform pad;
    [Tooltip("패드 화면의 내용 전체. 커지는 동안 서서히 나타난다")]
    [SerializeField] private CanvasGroup contentGroup;
    [Tooltip("패드 화면 안에서 앞으로 만들 화면들이 들어갈 자리")]
    [SerializeField] private RectTransform contentRoot;
    [Tooltip("앱 아이콘이 놓인 홈 화면. 앱을 열면 숨기고, 패드를 열 때마다 여기서 시작한다")]
    [SerializeField] private GameObject homeScreen;
    [Tooltip("패드 바깥의 어두운 배경 (클릭하면 닫힌다)")]
    [SerializeField] private Button backdropButton;

    [Header("HUD")]
    [Tooltip("오른쪽 위 태블릿 HUD. 패드가 나와 있는 동안은 숨긴다 (그 태블릿을 가져다 쓰는 것이므로)")]
    [SerializeField] private RectTransform hudRect;
    [SerializeField] private CanvasGroup hudGroup;
    [Tooltip("HUD 클릭 버튼 (클릭하면 패드가 열린다)")]
    [SerializeField] private Button hudButton;

    [Header("Animation")]
    [SerializeField] private KeyCode toggleKey = KeyCode.R;
    [Tooltip("HUD 자리에서 가운데까지 커지는 데(또는 돌아가는 데) 걸리는 시간(초)")]
    [Min(0f)] [SerializeField] private float moveDuration = 0.25f;
    [Tooltip("어두운 배경의 가장 진한 정도")]
    [Range(0f, 1f)] [SerializeField] private float backdropAlpha = 0.5f;

    private Graphic backdropGraphic;
    private float progress;        // 0 = HUD 자리(닫힘), 1 = 화면 가운데(열림)
    private Vector3 startPosition; // 패드가 출발하는 자리 (HUD의 중심, 패널 기준 좌표)
    private float startScale = 1f; // 패드가 HUD와 같은 크기로 보이는 배율
    private bool pausedTime;
    private GameObject currentApp; // 지금 열려 있는 앱 화면 (홈 화면이면 null)

    /// <summary>패드 화면 안에서 앞으로 만들 화면들이 들어갈 자리.</summary>
    public RectTransform ContentRoot => contentRoot;

    private void Awake()
    {
        Instance = this;
        IsOpen = false;
        if (panel != null) panel.SetActive(false);
        if (backdropButton != null)
        {
            backdropGraphic = backdropButton.GetComponent<Graphic>();
            backdropButton.onClick.AddListener(Close);
        }
        if (hudButton != null) hudButton.onClick.AddListener(Toggle);
    }

    private void OnDestroy()
    {
        ResumeTime();
        if (Instance == this)
        {
            Instance = null;
            IsOpen = false;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey)) Toggle();

        // ESC는 PauseManager가 한 곳에서 처리한다. 없는 씬에서만 여기서 닫는다
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape) && PauseManager.Instance == null) Back();

        if (panel == null || !panel.activeSelf) return;

        float target = IsOpen ? 1f : 0f;
        if (!Mathf.Approximately(progress, target))
        {
            // 게임 시간이 멈춰 있어도 움직여야 하므로 실제 시간으로 잰다
            float step = moveDuration > 0f ? Time.unscaledDeltaTime / moveDuration : 1f;
            progress = Mathf.MoveTowards(progress, target, step);
            ApplyProgress();
        }

        if (!IsOpen && progress <= 0f) FinishClose();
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
        Time.timeScale = 0f; // 패드를 보는 동안 게임 시간은 멈춘다
        pausedTime = true;

        if (!panel.activeSelf)
        {
            // 닫힌 상태에서 여는 경우: HUD가 있는 자리와 크기에서 출발한다
            panel.transform.SetAsLastSibling(); // 다른 HUD 위에 그린다
            panel.SetActive(true);
            MeasureStart();
            progress = 0f;
            GoHome(); // 열 때마다 홈 화면에서 시작한다
        }

        if (panelGroup != null) panelGroup.blocksRaycasts = true;
        if (hudGroup != null)
        {
            hudGroup.alpha = 0f;
            hudGroup.blocksRaycasts = false;
        }
        ApplyProgress();
    }

    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        ResumeTime();
        // 돌아가는 동안에는 클릭을 가로채지 않는다. 다 돌아가면 Update에서 FinishClose가 마무리한다
        if (panelGroup != null) panelGroup.blocksRaycasts = false;
    }

    /// <summary>앱 화면을 연다 (홈 화면이나 열려 있던 다른 앱은 숨긴다).</summary>
    public void OpenApp(GameObject app)
    {
        if (app == null || app == currentApp) return;

        if (currentApp != null) currentApp.SetActive(false);
        if (homeScreen != null) homeScreen.SetActive(false);
        currentApp = app;
        app.SetActive(true);
    }

    /// <summary>열려 있는 앱을 닫고 홈 화면으로 돌아간다.</summary>
    public void GoHome()
    {
        if (currentApp != null) currentApp.SetActive(false);
        currentApp = null;
        if (homeScreen != null) homeScreen.SetActive(true);
    }

    /// <summary>뒤로 가기(ESC): 앱이 열려 있으면 홈 화면으로, 홈 화면이면 패드를 닫는다.</summary>
    public void Back()
    {
        if (!IsOpen) return;

        if (currentApp != null) GoHome();
        else Close();
    }

    private void FinishClose()
    {
        panel.SetActive(false);
        if (hudGroup != null)
        {
            hudGroup.alpha = 1f;
            hudGroup.blocksRaycasts = true;
        }
    }

    private void ResumeTime()
    {
        if (!pausedTime) return;

        pausedTime = false;
        Time.timeScale = 1f;
    }

    // HUD의 중심과 크기를 재서, 패드가 HUD와 똑같이 겹쳐 보이는 출발 자리와 배율을 구한다
    private void MeasureStart()
    {
        startPosition = Vector3.zero;
        startScale = 1f;
        if (hudRect == null || pad == null) return;

        Vector3 hudCenter = hudRect.TransformPoint(hudRect.rect.center);
        startPosition = panel.transform.InverseTransformPoint(hudCenter);
        startPosition.z = 0f;
        if (pad.rect.width > 0f) startScale = hudRect.rect.width / pad.rect.width;
    }

    private void ApplyProgress()
    {
        float t = progress * progress * (3f - 2f * progress); // 부드럽게 출발하고 부드럽게 멈춘다

        if (pad != null)
        {
            pad.localPosition = Vector3.Lerp(startPosition, Vector3.zero, t);
            float scale = Mathf.Lerp(startScale, 1f, t);
            pad.localScale = new Vector3(scale, scale, 1f);
        }

        // 내용은 어느 정도 커진 뒤에 나타난다 (작을 때는 어차피 읽을 수 없다)
        if (contentGroup != null) contentGroup.alpha = Mathf.Clamp01((t - 0.35f) / 0.65f);

        if (backdropGraphic != null)
        {
            Color color = backdropGraphic.color;
            color.a = backdropAlpha * t;
            backdropGraphic.color = color;
        }
    }
}
