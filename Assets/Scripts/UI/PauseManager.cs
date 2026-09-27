using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

public class PauseManager : MonoBehaviour
{
    public static PauseManager Instance { get; private set; }

    [Header("UI Panels")]
    public GameObject pausePanel;
    public GameObject settingsPanel;

    [Header("Settings Controls")]
    public TMP_Dropdown resolutionDropdown;
    public TMP_Dropdown languageDropdown;
    public Slider volumeSlider;
    public Toggle fullscreenToggle;
    public Slider uiScaleSlider;

    [Header("Confirm Popup")]
    public GameObject confirmPopupPanel;

    private List<Resolution> filteredResolutions;

    public enum ExitTarget { None, MainMenu, QuitGame }
    private ExitTarget currentExitTarget = ExitTarget.None;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // [재수정] 원래 DontDestroyOnLoad였는데, 이게 진짜 원인이 된 버그가 있었음:
        // "메인메뉴로 나가기 → 이어하기"로 게임 씬을 다시 로드하면 이 오브젝트는
        // 살아남지만 pausePanel/settingsPanel/confirmPopupPanel 등 직렬화된 참조는
        // 첫 번째(이미 파괴된) 씬의 UI를 가리키게 됨. 그 상태에서 ESC를 누르면
        // PauseGame()이 Time.timeScale = 0f는 실행하는데 pausePanel이 죽은 참조라
        // 패널이 안 보이고, 다음 ESC에서도 "pausePanel.activeSelf" 판정이 죽은
        // 참조 때문에 항상 실패해 ResumeGame()이 절대 호출되지 않아 게임이 시간
        // 0으로 멈춘 채 풀리지 않는 문제가 있었음(사용자 재현: "새게임→이어하기
        // 후 ESC 누르면 게임이 멈춘다"). PauseManager는 메인메뉴 씬에서는 아예
        // 쓰이지도 않으므로(설정/일시정지 UI는 게임 씬 전용), 씬이 바뀔 때마다
        // 파괴되고 그 씬의 UI에 새로 연결된 인스턴스가 새로 생기도록 그냥 일반
        // 씬 오브젝트로 되돌린다. (이전에 넣었던 "메인메뉴 씬이면 Update 스킵"
        // 가드도 더 이상 필요 없어져서 같이 제거함.)

        // [임시 진단용 로그] ESC 먹통 버그가 New Game/Continue 양쪽 다 재발한다는
        // 보고가 있어, 다음 재현 시 정확히 어느 시점까지 실행됐는지 콘솔에서 바로
        // 보이도록 [DIAG] 태그를 붙인 로그를 추가함. 원인 확정되면 제거할 것.
        Debug.Log($"[DIAG] PauseManager.Awake() - Instance 할당 완료 (GameObject: {gameObject.name}, InstanceID: {GetInstanceID()})");
    }

    private void OnDestroy()
    {
        Debug.Log($"[DIAG] PauseManager.OnDestroy() 호출됨 (InstanceID: {GetInstanceID()}, Instance==this: {Instance == this})");
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        InitializeResolutions();
        
        if (volumeSlider != null)
        {
            volumeSlider.onValueChanged.AddListener(SetVolume);
            volumeSlider.value = AudioListener.volume;
        }
        
        if (resolutionDropdown != null)
        {
            resolutionDropdown.onValueChanged.AddListener(SetResolution);
        }

        if (languageDropdown != null && LocalizationManager.Instance != null)
        {
            languageDropdown.ClearOptions();
            languageDropdown.AddOptions(new List<string> { "한국어", "ENGLISH" });
            languageDropdown.value = (int)LocalizationManager.Instance.currentLanguage;
            languageDropdown.onValueChanged.AddListener(LocalizationManager.Instance.SetLanguage);
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.isOn = Screen.fullScreen;
            fullscreenToggle.onValueChanged.AddListener(SetFullscreen);
        }

        if (uiScaleSlider != null)
        {
            uiScaleSlider.value = 1.0f;
            uiScaleSlider.onValueChanged.AddListener(SetUIScale);
        }
    }

    private void Update()
    {
        // 임시 로드 단축키 (나중에 타이틀 화면으로 이관)
        if (Input.GetKeyDown(KeyCode.F9))
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.LoadGame();
            }
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            // [임시 진단용 로그]
            Debug.Log($"[DIAG] ESC 입력 감지 (InstanceID: {GetInstanceID()}, pausePanel null: {pausePanel == null}, pausePanel.activeSelf: {pausePanel != null && pausePanel.activeSelf})");

            // [Fix #6] 예전에는 여기서 단순히 return만 해서 FullInventoryUI 자신의
            // Escape 처리에 맡겼는데, 두 스크립트의 Update() 실행 순서가 정해져 있지
            // 않아 "인벤토리 닫자마자 일시정지 메뉴도 열림" 같은 순서 의존 버그가
            // 있었음. ESC 처리를 이 한 곳으로 모아, 인벤토리가 열려있으면 여기서
            // 직접 SetOpen(false)으로 닫고 그 프레임에는 일시정지 메뉴를 열지 않음.
            if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen)
            {
                Debug.Log("[DIAG] 인벤토리가 열려있어서 SetOpen(false)만 하고 리턴");
                FullInventoryUI.Instance.SetOpen(false);
                return;
            }

            if (confirmPopupPanel != null && confirmPopupPanel.activeSelf)
            {
                Debug.Log("[DIAG] confirmPopupPanel 활성 상태 -> CancelConfirm()");
                CancelConfirm();
            }
            else if (settingsPanel != null && settingsPanel.activeSelf)
            {
                Debug.Log("[DIAG] settingsPanel 활성 상태 -> CloseSettings()");
                CloseSettings();
            }
            else if (pausePanel != null && pausePanel.activeSelf)
            {
                Debug.Log("[DIAG] pausePanel 활성 상태 -> ResumeGame() 호출 직전");
                ResumeGame();
                Debug.Log("[DIAG] ResumeGame() 호출 직후");
            }
            else
            {
                Debug.Log("[DIAG] 아무 패널도 안 열려있음 -> PauseGame() 호출 직전");
                PauseGame();
                Debug.Log("[DIAG] PauseGame() 호출 직후");
            }
        }
    }

    public void PauseGame()
    {
        Debug.Log($"[DIAG] PauseGame() 진입 (Time.timeScale 변경 전: {Time.timeScale})");
        Time.timeScale = 0f;
        if (pausePanel != null) pausePanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(false);
        Debug.Log("[DIAG] PauseGame() 완료");
    }

    public void ResumeGame()
    {
        Debug.Log($"[DIAG] ResumeGame() 진입 (Time.timeScale 변경 전: {Time.timeScale})");
        Time.timeScale = 1f;
        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(false);
        Debug.Log("[DIAG] ResumeGame() 완료");
    }

    public void OpenSettings()
    {
        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
    }

    public void CloseSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(true);
    }

    public void SaveGame()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.SaveGame();
        }
        else
        {
            Debug.LogError("SaveManager 인스턴스를 찾을 수 없습니다.");
        }
    }

    // --- 종료 확인 팝업 로직 ---
    public void PromptMainMenu()
    {
        currentExitTarget = ExitTarget.MainMenu;
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(true);
    }

    public void PromptQuitGame()
    {
        currentExitTarget = ExitTarget.QuitGame;
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(true);
    }

    public void ConfirmSaveAndExit()
    {
        SaveGame();
        ExecuteExit();
    }

    public void ConfirmExitWithoutSave()
    {
        ExecuteExit();
    }

    public void CancelConfirm()
    {
        currentExitTarget = ExitTarget.None;
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(false);
    }

    private void ExecuteExit()
    {
        Time.timeScale = 1f; // 씬 전환 전 시간 흐름 정상화
        
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(false);

        if (currentExitTarget == ExitTarget.MainMenu)
        {
            // [Fix] 이전에는 "메인메뉴로 나가기"를 눌러도 실제로 메인메뉴 씬으로
            // 가지 않고, 에디터에서는 그냥 플레이 모드를 끄고 빌드에서는 게임을
            // 종료해버렸음(메인메뉴 씬이 아직 없던 시절의 임시 코드). 이제
            // MainMenuScene이 실제로 존재하고 Build Settings에도 등록되어 있으므로
            // 에디터/빌드 모두 동일하게 그 씬으로 전환한다.
            Debug.Log("메인 메뉴로 이동합니다.");
            SceneManager.LoadScene("MainMenuScene");
        }
        else if (currentExitTarget == ExitTarget.QuitGame)
        {
            Debug.Log("게임을 종료합니다.");
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
        
        currentExitTarget = ExitTarget.None;
    }
    // ----------------------------

    private void InitializeResolutions()
    {
        if (resolutionDropdown == null) return;

        Resolution[] allResolutions = Screen.resolutions;
        filteredResolutions = new List<Resolution>();
        List<string> options = new List<string>();
        int currentResolutionIndex = 0;

        for (int i = 0; i < allResolutions.Length; i++)
        {
            Resolution res = allResolutions[i];
            bool isDuplicate = false;
            
            // 주사율(Hz) 차이로 인한 중복 해상도 제거
            foreach (var filtered in filteredResolutions)
            {
                if (filtered.width == res.width && filtered.height == res.height)
                {
                    isDuplicate = true;
                    break;
                }
            }

            if (!isDuplicate)
            {
                filteredResolutions.Add(res);
                options.Add($"{res.width} x {res.height}{GetResolutionLabel(res.width, res.height)}");

                if (res.width == Screen.width && res.height == Screen.height)
                {
                    currentResolutionIndex = filteredResolutions.Count - 1;
                }
            }
        }

        resolutionDropdown.ClearOptions();
        resolutionDropdown.AddOptions(options);
        resolutionDropdown.value = currentResolutionIndex;
        resolutionDropdown.RefreshShownValue();
    }

    private string GetResolutionLabel(int width, int height)
    {
        if (width == 1280 && height == 720) return " (HD)";
        if (width == 1366 && height == 768) return " (HD)";
        if (width == 1600 && height == 900) return " (HD+)";
        if (width == 1920 && height == 1080) return " (FHD)";
        if (width == 2560 && height == 1080) return " (WFHD)";
        if (width == 2560 && height == 1440) return " (QHD)";
        if (width == 3440 && height == 1440) return " (WQHD)";
        if (width == 3840 && height == 2160) return " (4K UHD)";
        if (width == 5120 && height == 2880) return " (5K)";
        if (width == 7680 && height == 4320) return " (8K)";
        return "";
    }

    public void SetResolution(int index)
    {
        if (filteredResolutions == null || index < 0 || index >= filteredResolutions.Count) return;
        Resolution res = filteredResolutions[index];
        Screen.SetResolution(res.width, res.height, Screen.fullScreen);
        Debug.Log($"해상도 변경 완료: {res.width} x {res.height} (참고: 유니티 에디터 창 자체의 크기는 변하지 않지만, 실제 빌드된 게임에서는 정상적으로 적용됩니다.)");
    }

    public void SetFullscreen(bool isFullscreen)
    {
        Screen.fullScreen = isFullscreen;
        Debug.Log($"전체화면 설정 변경: {isFullscreen}");
    }

    public void SetVolume(float value)
    {
        AudioListener.volume = value;
    }

    public void SetUIScale(float scale)
    {
        CanvasScaler[] scalers = FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include);
        foreach (CanvasScaler scaler in scalers)
        {
            if (scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                scaler.referenceResolution = new Vector2(1920f / scale, 1080f / scale);
            }
        }
        Debug.Log($"UI 스케일 변경: {scale}x");
    }
}
