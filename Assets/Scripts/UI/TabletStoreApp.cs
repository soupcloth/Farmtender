using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 태블릿의 상점 앱. 위쪽에 신품/중고 탭이 있고, 고른 탭의 화면만 보여준다.
/// 탭은 클릭하거나 A/D(←/→)로 바꾼다. 상품 목록은 각 탭 화면(pages) 아래에 만든다.
/// </summary>
public class TabletStoreApp : MonoBehaviour
{
    public const int NewTab = 0;   // 신품
    public const int UsedTab = 1;  // 중고

    [Tooltip("홈 화면으로 돌아가는 버튼")]
    [SerializeField] private Button backButton;

    [Header("Tabs (0 = 신품, 1 = 중고)")]
    [SerializeField] private Button[] tabButtons;
    [SerializeField] private Image[] tabBackgrounds;
    [SerializeField] private TMP_Text[] tabLabels;
    [Tooltip("탭마다 보여줄 화면 (탭과 같은 순서)")]
    [SerializeField] private GameObject[] pages;

    [Header("Tab Colors")]
    [SerializeField] private Color selectedBackground = new Color(1f, 1f, 1f, 0.16f);
    [SerializeField] private Color unselectedBackground = new Color(1f, 1f, 1f, 0f);
    [SerializeField] private Color selectedText = new Color(0.96f, 0.97f, 1f, 1f);
    [SerializeField] private Color unselectedText = new Color(0.62f, 0.66f, 0.76f, 1f);

    /// <summary>지금 고른 탭 (NewTab 또는 UsedTab).</summary>
    public int CurrentTab { get; private set; }

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(GoHome);

        if (tabButtons == null) return;
        for (int i = 0; i < tabButtons.Length; i++)
        {
            if (tabButtons[i] == null) continue;
            int index = i; // 람다가 반복 변수를 공유하지 않게 복사
            tabButtons[i].onClick.AddListener(() => SelectTab(index));
        }
    }

    private void OnEnable()
    {
        SelectTab(NewTab); // 앱을 열 때마다 신품 탭에서 시작한다
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) SelectTab(CurrentTab - 1);
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) SelectTab(CurrentTab + 1);
    }

    public void SelectTab(int index)
    {
        int count = pages != null ? pages.Length : 0;
        if (count == 0) return;

        CurrentTab = Mathf.Clamp(index, 0, count - 1);

        for (int i = 0; i < count; i++)
        {
            bool selected = i == CurrentTab;
            if (pages[i] != null) pages[i].SetActive(selected);
            if (tabBackgrounds != null && i < tabBackgrounds.Length && tabBackgrounds[i] != null)
                tabBackgrounds[i].color = selected ? selectedBackground : unselectedBackground;
            if (tabLabels != null && i < tabLabels.Length && tabLabels[i] != null)
                tabLabels[i].color = selected ? selectedText : unselectedText;
        }
    }

    private void GoHome()
    {
        if (TabletUI.Instance != null) TabletUI.Instance.GoHome();
    }
}
