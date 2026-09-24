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

    private Transform target;
    private Camera mainCam;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        mainCam = Camera.main;
        // Awake에서는 비활성화하지 않음: Awake가 실행되어야 Instance가 설정됨
    }

    private void Start()
    {
        // Awake 이후 Start에서 비활성화 → Instance는 이미 설정된 상태
        HideTooltip();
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
