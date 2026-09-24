using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 상호작용 프롬프트 텍스트를 화면에 표시하는 HUD 싱글턴입니다.
/// PlayerInteraction에서 감지 결과에 따라 ShowPrompt / HidePrompt를 호출합니다.
/// </summary>
public class InteractionHUD : MonoBehaviour
{
    // ── Singleton ───────────────────────────────────────────────
    public static InteractionHUD Instance { get; private set; }

    // ── References ──────────────────────────────────────────────
    [Header("UI References")]
    [Tooltip("상호작용 안내 문구를 표시할 Text 컴포넌트")]
    [SerializeField] private TextMeshProUGUI promptText;

    // ── Lifecycle ───────────────────────────────────────────────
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
        // 퀵바가 커지고 불투명해졌으므로 겹치지 않게 프롬프트 UI를 위로 올려줍니다.
        if (promptText != null)
        {
            Transform bgTransform = promptText.transform.parent;
            if (bgTransform != null)
            {
                RectTransform bgRt = bgTransform.GetComponent<RectTransform>();
                if (bgRt != null)
                {
                    bgRt.anchoredPosition = new Vector2(0f, 250f); // 퀵바, 아이템이름보다 높게 배치
                }
                
                // Z오더를 최상단으로 올려서 퀵바에 가려지지 않게 방어
                bgTransform.SetAsLastSibling();
            }
        }

        HidePrompt();
    }

    // ── Public API ──────────────────────────────────────────────

    /// <summary>
    /// 프롬프트 텍스트를 활성화하고 내용을 갱신합니다.
    /// </summary>
    /// <param name="text">표시할 상호작용 안내 문구</param>
    public void ShowPrompt(string text)
    {
        if (promptText == null) return;

        promptText.text = text;

        // 배경 패널(부모)을 포함하여 활성화
        GameObject target = promptText.transform.parent != null
            ? promptText.transform.parent.gameObject
            : promptText.gameObject;
        target.SetActive(true);
    }

    /// <summary>
    /// 프롬프트 텍스트를 비활성화하여 숨깁니다.
    /// </summary>
    public void HidePrompt()
    {
        if (promptText == null) return;

        promptText.text = string.Empty;

        GameObject target = promptText.transform.parent != null
            ? promptText.transform.parent.gameObject
            : promptText.gameObject;
        target.SetActive(false);
    }
}
