using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 월드 상의 특정 대상(작물) 위에 떠서 정보를 표시하는 플로팅 툴팁입니다.
/// 대상의 위쪽에 놓이고, 크기는 화면 높이에만 비례합니다 (UI 크기 설정과 무관).
/// 마우스 클릭을 가로채지 않아서, 툴팁이 떠 있어도 그 뒤의 칸을 그대로 누를 수 있습니다.
/// </summary>
[DefaultExecutionOrder(1000)] // 카메라가 이번 프레임 위치로 옮겨진 뒤에 툴팁 위치를 잡아야 떨리지 않는다
public class FloatingTooltip : MonoBehaviour
{
    public static FloatingTooltip Instance { get; private set; }

    [Header("UI References")]
    public RectTransform rectTransform;
    public TextMeshProUGUI tooltipText;

    [Header("Settings")]
    [Tooltip("대상의 중심에서 얼마나 위에 띄울지 (월드 좌표). 툴팁의 아래쪽 가운데가 이 위치에 놓인다")]
    public Vector3 offset = new Vector3(0, 0.75f, 0);

    [Tooltip("툴팁의 크기 (1 = 원래 크기). 1080p 화면 기준이며 화면 높이에 비례한다")]
    [SerializeField] private float tooltipScale = 0.45f;

    [Header("Progress Bar")]
    [SerializeField] private float barHeight = 14f;
    [SerializeField] private float barSidePadding = 20f;
    [SerializeField] private float barBottomPadding = 10f;
    [SerializeField] private Color barBackgroundColor = new Color(0f, 0f, 0f, 0.6f);
    [SerializeField] private Color barFillColor = new Color(0.4f, 1f, 0.4f, 1f);

    private Transform target;
    private Camera mainCam;
    private Canvas canvas;
    private GameObject barRoot;
    private RectTransform barFill;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        mainCam = Camera.main;
        canvas = GetComponentInParent<Canvas>();
        CreateProgressBar();

        // 아래쪽 가운데를 기준점으로 삼아, 툴팁이 대상 위쪽으로 놓이게 한다
        if (rectTransform != null) rectTransform.pivot = new Vector2(0.5f, 0f);

        // 툴팁이 마우스 클릭을 가로채지 않게 한다 (툴팁 뒤의 칸도 클릭할 수 있어야 한다)
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        // Awake에서는 비활성화하지 않음: Awake가 실행되어야 Instance가 설정됨
    }

    private void Start()
    {
        // Awake 이후 Start에서 비활성화 → Instance는 이미 설정된 상태
        HideTooltip();
    }

    private void CreateProgressBar()
    {
        if (rectTransform == null) return;

        // 텍스트 아래 공간 확보 (레이아웃 그룹 하단 패딩 확장)
        LayoutGroup layout = GetComponent<LayoutGroup>();
        if (layout != null)
        {
            layout.padding.bottom += Mathf.RoundToInt(barHeight + barBottomPadding);
        }

        barRoot = new GameObject("ProgressBar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        barRoot.transform.SetParent(transform, false);
        barRoot.GetComponent<LayoutElement>().ignoreLayout = true;
        barRoot.GetComponent<Image>().color = barBackgroundColor;
        barRoot.GetComponent<Image>().raycastTarget = false;

        RectTransform bgRt = (RectTransform)barRoot.transform;
        bgRt.anchorMin = new Vector2(0f, 0f);
        bgRt.anchorMax = new Vector2(1f, 0f);
        bgRt.pivot = new Vector2(0.5f, 0f);
        bgRt.offsetMin = new Vector2(barSidePadding, barBottomPadding);
        bgRt.offsetMax = new Vector2(-barSidePadding, barBottomPadding + barHeight);

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(barRoot.transform, false);
        fill.GetComponent<Image>().color = barFillColor;
        fill.GetComponent<Image>().raycastTarget = false;

        barFill = (RectTransform)fill.transform;
        barFill.anchorMin = Vector2.zero;
        barFill.anchorMax = new Vector2(0f, 1f);
        barFill.offsetMin = Vector2.zero;
        barFill.offsetMax = Vector2.zero;

        barRoot.SetActive(false);
    }

    /// <summary>진행도 바 표시/갱신. progress가 0 미만이면 바를 숨깁니다. (왼쪽부터 채워짐)</summary>
    public void SetProgress(float progress)
    {
        if (barRoot == null) return;
        bool show = progress >= 0f;
        if (barRoot.activeSelf != show) barRoot.SetActive(show);
        if (show) barFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
    }

    public void ShowTooltip(Transform newTarget, string text)
    {
        target = newTarget;
        
        if (tooltipText != null)
        {
            tooltipText.text = text;
        }

        gameObject.SetActive(true);
        UpdatePosition(); // 깜빡임 방지를 위해 즉시 위치 갱신
    }

    public void HideTooltip()
    {
        SetProgress(-1f);
        target = null;
        gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (target != null && gameObject.activeSelf)
        {
            UpdatePosition();
        }
    }

    private void UpdatePosition()
    {
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null || target == null || rectTransform == null) return;

        // 대상의 월드 위치 + 오프셋을 화면 좌표로 변환하여 UI 패널 이동
        rectTransform.position = mainCam.WorldToScreenPoint(target.position + offset);

        // 화면 높이에만 비례하는 크기 (UI 크기 설정이 캔버스 배율을 바꿔도 툴팁 크기는 그대로다)
        float canvasScale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        float size = tooltipScale * (Screen.height / 1080f) / canvasScale;
        rectTransform.localScale = new Vector3(size, size, 1f);
    }
}
