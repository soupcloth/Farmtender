using UnityEngine;

// [Fix #9] 이 파일이 EUC-KR(CP949) 인코딩으로 저장되어 있어서 한글 주석이
// "F1 Ű�� ���� ���̵� �г��� �Ѱ� ���ϴ�." 처럼 깨져 보이던 문제를 수정.
// 프로젝트의 다른 스크립트들과 동일하게 UTF-8로 다시 저장함(내용은 그대로,
// 인코딩만 복구).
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
