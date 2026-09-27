using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;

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
        DontDestroyOnLoad(gameObject);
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
            // [Fix #6] 예전에는 여기서 단순히 return만 해서 FullInventoryUI 자신의
            // Escape 처리에 맡겼는데, 두 스크립트의 Update() 실행 순서가 정해져 있지
            // 않아 "인벤토리 닫자마자 일시정지 메뉴도 열림" 같은 순서 의존 버그가
            // 있었음. ESC 처리를 이 한 곳으로 모아, 인벤토리가 열려있으면 여기서
            // 직접 SetOpen(false)으로 닫고 그 프레임에는 일시정지 메뉴를 열지 않음.
            if (FullInventoryUI.Instance != null && FullInventoryUI.Instance.isOpen)
            {
                FullInventoryUI.Instance.SetOpen(false);
                return;
            }

            if (confirmPopupPanel != null && confirmPopupPanel.activeSelf)
            {
                CancelConfirm();
            }
            else if (settingsPanel != null && settingsPanel.activeSelf)
            {
                CloseSettings();
            }
            else if (pausePanel != null && pausePanel.activeSelf)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }
    }

    public void PauseGame()
    {
        Time.timeScale = 0f;
        if (pausePanel != null) pausePanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(false);
    }

    public void ResumeGame()
    {
        Time.timeScale = 1f;
        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (confirmPopupPanel != null) confirmPopupPanel.SetActive(false);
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
            Debug.Log("메인 메뉴로 이동합니다. (현재는 씬이 없어 에디터 플레이 모드를 종료합니다)");
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            // 실제 게임에서는 UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu"); 등을 사용하세요.
            Application.Quit();
            #endif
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
