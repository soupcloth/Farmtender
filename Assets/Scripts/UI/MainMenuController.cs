using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.IO;

public class MainMenuController : MonoBehaviour
{
    [Header("Scene Transition")]
    [Tooltip("진입할 메인 농장 씬 이름")]
    public string gameSceneName = "TestScene"; // 생성형 테스트 씬 (Assets/Scenes/Generated/TestScene.unity)

    [Header("UI References")]
    public Button btnNewGame;
    public Button btnContinue;
    public Button btnSettings;
    public Button btnQuit;
    public GameObject settingsPanel;
    public Button btnCloseSettings; // 닫기 버튼 추가

    private void Start()
    {
        // 1. 이어하기 버튼 활성화/비활성화 처리
        // [Fix #1] 실제 저장 파일명은 SaveManager.SaveFilePath("SaveData.json")인데
        // 기존 코드는 "GameData.json"이라는 존재하지 않는 파일명을 확인하고 있어서
        // 이어하기 버튼이 항상 비활성화되던 문제를 수정.
        string saveFilePath = SaveManager.SaveFilePath;
        if (File.Exists(saveFilePath))
        {
            if (btnContinue != null) btnContinue.interactable = true;
        }
        else
        {
            if (btnContinue != null) btnContinue.interactable = false;
        }

        // 2. 버튼 이벤트 리스너 연결
        if (btnNewGame != null) btnNewGame.onClick.AddListener(OnClickNewGame);
        if (btnContinue != null) btnContinue.onClick.AddListener(OnClickContinue);
        if (btnSettings != null) btnSettings.onClick.AddListener(OnClickSettings);
        if (btnQuit != null) btnQuit.onClick.AddListener(OnClickQuit);
        if (btnCloseSettings != null) btnCloseSettings.onClick.AddListener(OnClickCloseSettings);

        // 환경설정 패널 초기 상태 비활성화
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }

    public void OnClickNewGame()
    {
        Debug.Log("새 게임 시작!");

        // [Fix - 메인메뉴 나가기 대응] InventoryManager/TimeManager는 DontDestroyOnLoad
        // 싱글턴이라, 한 번 플레이한 뒤 "메인메뉴로 나가기"로 돌아와 "새 게임"을 다시
        // 눌러도 그 오브젝트들이 파괴되지 않아 Awake()가 재실행되지 않는다. 그 결과
        // 이전 플레이의 인벤토리/시간이 "새 게임"에도 그대로 남아있는 문제가 있어,
        // 여기서 명시적으로 리셋한다. (메인메뉴에서 처음 게임을 시작하는 경우엔 아직
        // 이 매니저들이 생성되기 전이라 Instance가 null이므로 안전하게 스킵됨.)
        if (InventoryManager.Instance != null) InventoryManager.Instance.ResetInventory();
        if (TimeManager.Instance != null) TimeManager.Instance.ResetToNow();
        if (MoneyManager.Instance != null) MoneyManager.Instance.ResetBalance();

        PlayerPrefs.SetInt("IsNewGame", 1);
        PlayerPrefs.Save();
        LoadGameScene();
    }

    public void OnClickContinue()
    {
        Debug.Log("게임 이어하기!");
        PlayerPrefs.SetInt("IsNewGame", 0);
        PlayerPrefs.Save();
        LoadGameScene();
    }

    public void OnClickSettings()
    {
        Debug.Log("환경설정 창 열기");
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(true);
        }
    }

    public void OnClickCloseSettings()
    {
        if (settingsPanel != null)
        {
            settingsPanel.SetActive(false);
        }
    }

    public void OnClickQuit()
    {
        Debug.Log("게임 종료");
        Application.Quit();
        
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private void LoadGameScene()
    {
        if (!string.IsNullOrEmpty(gameSceneName))
        {
            SceneManager.LoadScene(gameSceneName);
        }
        else
        {
            Debug.LogError("gameSceneName이 설정되지 않았습니다.");
        }
    }
}
