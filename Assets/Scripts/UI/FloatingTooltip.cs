using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 월드 상의 특정 대상 머리 위를 따라다니며 정보를 표시하는 플로팅 툴팁입니다.
/// </summary>
public class FloatingTooltip : MonoBehaviour
{
    public static FloatingTooltip Instance { get; private set; }

    [Header("UI References")]
    public RectTransform rectTransform;
    public TextMeshProUGUI tooltipText;

    [Header("Settings")]
    [Tooltip("대상으로부터 얼마나 위에 띄울지 (World Space Y축 기준)")]
    public Vector3 offset = new Vector3(0, 1.0f, 0);

    [Header("Progress Bar")]
    [SerializeField] private float barHeight = 14f;
    [SerializeField] private float barSidePadding = 20f;
    [SerializeField] private float barBottomPadding = 10f;
    [SerializeField] private Color barBackgroundColor = new Color(0f, 0f, 0f, 0.6f);
    [SerializeField] private Color barFillColor = new Color(0.4f, 1f, 0.4f, 1f);

    private Transform target;
    private Camera mainCam;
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
        CreateProgressBar();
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
        if (mainCam != null && target != null && rectTransform != null)
        {
            // 대상의 월드 위치 + 오프셋을 화면 좌표로 변환하여 UI 패널 이동
            Vector3 screenPos = mainCam.WorldToScreenPoint(target.position + offset);
            rectTransform.position = screenPos;
        }
    }
}
