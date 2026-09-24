using UnityEngine;

/// <summary>
/// F1 키로 조작 가이드 패널을 켜고 끕니다.
/// </summary>
public class KeyHelpPanel : MonoBehaviour
{
    public static KeyHelpPanel Instance { get; private set; }

    [Header("UI 참조")]
    public GameObject helpPanel;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (helpPanel != null)
            helpPanel.SetActive(true); // 기본: 켜진 상태로 시작
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            if (helpPanel != null)
            {
                bool next = !helpPanel.activeSelf;
                helpPanel.SetActive(next);
                Debug.Log($"[KeyHelpPanel] 도움말 패널 {(next ? "표시" : "숨김")}");
            }
        }
    }
}
